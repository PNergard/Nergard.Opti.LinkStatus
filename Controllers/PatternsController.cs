using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Nergard.Opti.LinkStatus.Models;
using Nergard.Opti.LinkStatus.Patterns;
using Nergard.Opti.LinkStatus.Resources;

namespace Nergard.Opti.LinkStatus.Controllers;

/// <summary>
/// Exclude patterns view (spec §6.3). Everyone in AllowedRoles sees the list read-only (§11.32);
/// only PatternEditorRoles can open the editor, save, delete or preview (§11.25), enforced per action.
/// </summary>
[Authorize(Policy = LinkStatusRoutes.AccessPolicy)]
[Route(LinkStatusRoutes.Patterns)]
public class PatternsController(
    IExcludePatternStore store,
    ExcludePatternMatcher matcher,
    PatternPreviewService previews,
    IAuthorizationService authorization,
    IOptions<LinkStatusOptions> options) : Controller
{
    private const string ViewPath = $"{LinkStatusRoutes.ViewRoot}/Patterns/Index.cshtml";
    private const string PreviewPartial = $"{LinkStatusRoutes.ViewRoot}/Patterns/_Preview.cshtml";
    private const int MaxNameLength = 200;
    private const int MaxPatternLength = 2000;
    private const int MaxCommentLength = 2000;

    [HttpGet("")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(Guid? id, bool @new = false, string? host = null)
    {
        if (!options.Value.Features.ExcludePatterns)
        {
            return NotFound();
        }

        var canEdit = await CanEditAsync();
        PatternForm? form = null;

        if (canEdit && id is { } patternId)
        {
            if (store.Get(patternId) is not { } existing)
            {
                return Redirect(BaseUrl);
            }

            form = PatternForm.From(existing);
        }
        else if (canEdit && @new)
        {
            // "Exclude…" from a report row pre-fills a pattern for the link's domain.
            form = string.IsNullOrWhiteSpace(host)
                ? new PatternForm()
                : new PatternForm { Name = host.Trim(), Pattern = $"^https?://{Regex.Escape(host.Trim())}([:/?#]|$)" };
        }

        return Render(form, canEdit);
    }

    [HttpPost("save")]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = LinkStatusRoutes.PatternEditorPolicy)]
    public IActionResult Save(PatternForm form)
    {
        if (!options.Value.Features.ExcludePatterns)
        {
            return NotFound();
        }

        form.Name = (form.Name ?? string.Empty).Trim();
        form.Pattern = form.Pattern ?? string.Empty;
        form.Comment = string.IsNullOrWhiteSpace(form.Comment) ? null : form.Comment.Trim();

        var nameError = form.Name.Length switch
        {
            0 => Strings.PatternNameRequired,
            > MaxNameLength => Strings.PatternNameTooLong,
            _ => null,
        };
        var patternError = form.Pattern.Length > MaxPatternLength
            ? Strings.PatternTooLong
            : PatternRegex.Validate(form.Pattern, options.Value.RegexTimeout);
        var commentError = form.Comment?.Length > MaxCommentLength ? Strings.PatternCommentTooLong : null;

        if (form.Id is { } existingId && store.Get(existingId) is null)
        {
            // Deleted by someone else meanwhile: keep the input and offer to save it as a new pattern.
            form.Id = null;
            return Render(form, canEdit: true, nameError, patternError, commentError, notice: Strings.PatternGone);
        }

        if (nameError is not null || patternError is not null || commentError is not null)
        {
            return Render(form, canEdit: true, nameError, patternError, commentError);
        }

        var id = form.Id ?? Guid.NewGuid();
        store.Save(new ExcludePattern(id, form.Name, form.Pattern, form.Comment, form.Enabled));
        matcher.Invalidate();

        return Redirect($"{BaseUrl}?id={id}");
    }

    [HttpPost("delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = LinkStatusRoutes.PatternEditorPolicy)]
    public IActionResult Delete(Guid id)
    {
        if (!options.Value.Features.ExcludePatterns)
        {
            return NotFound();
        }

        store.Delete(id);
        matcher.Invalidate();
        return Redirect(BaseUrl);
    }

    /// <summary>Live preview: returns the server-rendered preview fragment (spec §11.42).</summary>
    [HttpPost("preview")]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = LinkStatusRoutes.PatternEditorPolicy)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Preview(string? pattern)
    {
        if (!options.Value.Features.ExcludePatterns)
        {
            return NotFound();
        }

        var preview = (pattern?.Length ?? 0) > MaxPatternLength
            ? PatternPreview.Invalid(Strings.PatternTooLong)
            : previews.Preview(pattern);

        Response.Headers["X-Nls-Pattern-Valid"] = preview.Valid ? "true" : "false";
        return PartialView(PreviewPartial, new PreviewViewModel(preview));
    }

    private string BaseUrl => Url.Content("~/" + LinkStatusRoutes.Patterns);

    private async Task<bool> CanEditAsync() =>
        (await authorization.AuthorizeAsync(User, LinkStatusRoutes.PatternEditorPolicy)).Succeeded;

    private IActionResult Render(PatternForm? form, bool canEdit, string? nameError = null, string? patternError = null, string? commentError = null, string? notice = null)
    {
        matcher.EnsureSeeded(); // seed patterns show up even if the job never ran
        var (patterns, excluded) = previews.Counts(store.GetAll());
        var preview = form is not null && patternError is null && form.Pattern.Length > 0
            ? previews.Preview(form.Pattern)
            : null;

        return View(ViewPath, new PatternsViewModel
        {
            Patterns = patterns,
            ExcludedTotal = excluded,
            CanEdit = canEdit,
            BaseUrl = BaseUrl,
            Form = form,
            NameError = nameError,
            PatternError = patternError,
            CommentError = commentError,
            Notice = notice,
            Preview = preview,
        });
    }
}
