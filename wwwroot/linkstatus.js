// Nergard.Opti.LinkStatus — progressive enhancement only (spec §11.42).
// The server renders all HTML; this file never builds markup.
(function () {
  'use strict';

  function ready(fn) {
    if (document.readyState !== 'loading') { fn(); } else { document.addEventListener('DOMContentLoaded', fn); }
  }

  // ---------------------------------------------------------------------------------------------
  // In-place navigation. Links and forms inside the tool fetch the same URL the browser would load
  // and swap only the tool's own root (.nls), so Optimizely's shell (left rail, top bar) is not
  // rebuilt on every click. The server is unchanged: it returns the full page, we take .nls out of it.
  // Anything we can't handle in place falls back to a normal page load.
  // ---------------------------------------------------------------------------------------------

  var TOOL_PATH = '/nergard/linkstatus';
  var navSequence = 0;

  function rootElement() { return document.querySelector('.nls'); }

  function isToolUrl(url) {
    if (url.origin !== location.origin) { return false; }
    var path = url.pathname.toLowerCase();
    var i = path.indexOf(TOOL_PATH);
    // Exports are downloads, not pages.
    return i >= 0 && path.indexOf(TOOL_PATH + '/export/', i) !== i;
  }

  // Which control had focus, so it can get it back after the swap (filters re-render the form).
  function focusKey() {
    var el = document.activeElement;
    var root = rootElement();
    if (!el || !root || !root.contains(el)) { return null; }
    if (el.id) { return '#' + CSS.escape(el.id); }
    if (el.name) { return '[name="' + CSS.escape(el.name) + '"]'; }
    return null;
  }

  function navigate(url, init, options) {
    var current = ++navSequence;
    var root = rootElement();
    if (root) { root.setAttribute('aria-busy', 'true'); }

    return fetch(url, Object.assign({ credentials: 'same-origin', headers: { 'X-Requested-With': 'fetch' } }, init))
      .then(function (response) {
        var type = response.headers.get('Content-Type') || '';
        if (!response.ok || type.indexOf('text/html') < 0) { throw response; }
        return response.text().then(function (html) { return { html: html, url: response.url }; });
      })
      .then(function (result) {
        if (current !== navSequence) { return; } // a newer navigation is on its way
        var doc = new DOMParser().parseFromString(result.html, 'text/html');
        var next = doc.querySelector('.nls');
        var finalUrl = new URL(result.url);
        // Not our page (e.g. a login redirect): let the browser load it for real.
        if (!next || !root || !isToolUrl(finalUrl)) { throw result; }

        root.innerHTML = next.innerHTML;
        root.removeAttribute('aria-busy');
        document.title = doc.title;

        // Same URL again (e.g. Acknowledge redirects back to the current view): no new history entry.
        if (options.push && finalUrl.href !== location.href) { history.pushState({ nls: true }, '', finalUrl.href); }

        enhance(root);

        var target = options.focus && root.querySelector(options.focus);
        if (target) { target.focus({ preventScroll: true }); }
        if (options.scrollTop) { window.scrollTo(0, 0); }
      })
      .catch(function (failure) {
        if (current !== navSequence) { return; }
        // A failed or foreign response: load the final URL normally (a POST has already run, so
        // never resubmit it; going to where the server sent us is the same as the no-JS path).
        // A foreign page we were redirected to (login) is loaded as is; otherwise the GET URL, or for a POST the current page.
        location.assign(failure && failure.html !== undefined ? failure.url : (options.fallback || url));
      });
  }

  function onClick(event) {
    if (event.defaultPrevented || event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) { return; }
    var link = event.target.closest && event.target.closest('a[href]');
    var root = rootElement();
    if (!link || !root || !root.contains(link)) { return; }
    if (link.target || link.hasAttribute('download')) { return; } // e.g. "open in edit mode" (target=_top)

    var url = new URL(link.href, location.href);
    if (!isToolUrl(url)) { return; }

    event.preventDefault();
    navigate(url.href, { method: 'GET' }, { push: true, scrollTop: true });
  }

  function onSubmit(event) {
    if (event.defaultPrevented) { return; }
    var form = event.target;
    var root = rootElement();
    if (!root || !root.contains(form)) { return; }

    var submitter = event.submitter || null;
    var action = new URL((submitter && submitter.getAttribute('formaction')) || form.getAttribute('action') || location.href, location.href);
    var method = ((submitter && submitter.getAttribute('formmethod')) || form.getAttribute('method') || 'get').toLowerCase();
    if (!isToolUrl(action)) { return; }

    var data = new FormData(form, submitter);
    var focus = focusKey();
    event.preventDefault();

    if (method === 'get') {
      action.search = new URLSearchParams(data).toString();
      navigate(action.href, { method: 'GET' }, { push: true, focus: focus });
    } else {
      // POST then redirect (Acknowledge, pattern save/delete): fetch follows the redirect and we
      // show where it lands. On failure reload the current page, never GET the POST endpoint.
      navigate(action.href, {
        method: 'POST',
        headers: { 'Content-Type': 'application/x-www-form-urlencoded', 'X-Requested-With': 'fetch' },
        body: new URLSearchParams(data).toString()
      }, { push: true, focus: focus, fallback: location.href });
    }
  }

  function onPopState() {
    if (!rootElement()) { return; }
    navigate(location.href, { method: 'GET' }, { push: false });
  }

  // Filters: submit when a select or checkbox changes (incl. controls tied to the form via form="",
  // like rows per page). Delegated, so it survives swaps. Text search submits on Enter (native).
  function onChange(event) {
    var target = event.target;
    if (!target || !(target.tagName === 'SELECT' || target.type === 'checkbox')) { return; }
    var form = target.form;
    if (!form || !form.hasAttribute('data-nls-autosubmit')) { return; }
    form.requestSubmit ? form.requestSubmit() : form.submit();
  }

  // ---------------------------------------------------------------------------------------------
  // Per-render enhancements: run on load and after every swap.
  // ---------------------------------------------------------------------------------------------

  function enhance(scope) {
    scope.querySelectorAll('form[data-nls-autosubmit] [data-nls-noscript]').forEach(function (el) { el.hidden = true; });
    scope.querySelectorAll('form[data-nls-pattern-form]').forEach(enhancePatternForm);
  }

  // Pattern editor: live preview. The server validates and renders the fragment; this only swaps it
  // in, mirrors the server's validation message into the field error, and toggles Save.
  function enhancePatternForm(form) {
    var input = form.querySelector('[data-nls-pattern-input]');
    var target = form.querySelector('[data-nls-preview]');
    var error = form.querySelector('#nls-pattern-error');
    var save = form.querySelector('[data-nls-save]');
    var url = form.getAttribute('data-nls-preview-url');
    if (!input || !target || !url) { return; }

    var timer = null;
    var sequence = 0;

    function setError(message) {
      var invalid = !!message;
      if (error) {
        error.textContent = message || '';
        error.hidden = !invalid;
      }
      input.classList.toggle('nls-input--invalid', invalid);
      if (invalid) { input.setAttribute('aria-invalid', 'true'); } else { input.removeAttribute('aria-invalid'); }
      if (save) { save.disabled = invalid; }
    }

    function refresh() {
      var current = ++sequence;
      // The whole form: carries the antiforgery token under whatever field name the host configured.
      var body = new URLSearchParams(new FormData(form));

      fetch(url, {
        method: 'POST',
        credentials: 'same-origin',
        headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
        body: body.toString()
      }).then(function (response) {
        // A redirect (expired login) or a response without our header is not a preview.
        var header = response.headers.get('X-Nls-Pattern-Valid');
        if (!response.ok || response.redirected || header === null) { throw new Error('Preview failed: ' + response.status); }
        var valid = header === 'true';
        return response.text().then(function (html) { return { valid: valid, html: html }; });
      }).then(function (result) {
        if (current !== sequence) { return; } // a newer request is on its way
        target.innerHTML = result.html; // server-rendered, HTML-encoded fragment
        var marker = target.querySelector('[data-nls-preview-error]');
        setError(result.valid ? '' : (marker && marker.getAttribute('data-nls-preview-error')) || '');
      }).catch(function () { /* keep the last preview; Save still validates on the server */ });
    }

    // Save stays enabled in the HTML so the form works without JS; with JS it follows validation.
    if (save && error && !error.hidden) { save.disabled = true; }

    input.addEventListener('input', function () {
      if (timer) { clearTimeout(timer); }
      timer = setTimeout(refresh, 300);
    });
  }

  ready(function () {
    var root = rootElement();
    if (!root) { return; }
    enhance(root);

    if (window.fetch && window.DOMParser && window.history && history.pushState && window.CSS && CSS.escape) {
      history.replaceState({ nls: true }, '', location.href);
      document.addEventListener('click', onClick);
      document.addEventListener('submit', onSubmit);
      window.addEventListener('popstate', onPopState);
    }
    document.addEventListener('change', onChange);
  });
})();
