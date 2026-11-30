using System.Globalization;
using EPiServer.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Nergard.Opti.LinkStatus.Acknowledgements;
using Nergard.Opti.LinkStatus.Export;
using Nergard.Opti.LinkStatus.Models;
using Nergard.Opti.LinkStatus.Resources;
using Nergard.Opti.LinkStatus.Services;

namespace Nergard.Opti.LinkStatus.Controllers;

/// <summary>Broken links view (spec §6.2), exports (§11.27) and acknowledge (§6.4). The query string is the view state.</summary>
[Authorize(Policy = LinkStatusRoutes.AccessPolicy)]
[Route(LinkStatusRoutes.Base)]
public class BrokenLinksController(
    ILinkStatusService service,
    IAcknowledgementStore acknowledgements,
    IEnumerable<IExportFormat> exportFormats,
    IOptions<LinkStatusOptions> options,
    IAuthorizationService authorization,
    TimeProvider timeProvider) : Controller
{
    [HttpGet("")]
    [HttpGet("broken")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index([FromQuery] ReportParameters parameters)
    {
        var settings = options.Value;
        var report = service.GetReport(BuildQuery(parameters, settings));
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var patternsEnabled = settings.Features.ExcludePatterns;
        var canEditPatterns = patternsEnabled
            && (await authorization.AuthorizeAsync(User, LinkStatusRoutes.PatternEditorPolicy)).Succeeded;

        var model = new BrokenLinksViewModel(report, settings, now, Url.Content("~/" + LinkStatusRoutes.Base))
        {
            PatternsUrl = patternsEnabled ? Url.Content("~/" + LinkStatusRoutes.Patterns) : null,
            CanEditPatterns = canEditPatterns,
            CanAcknowledge = settings.Features.Acknowledge,
            ExportFormats = EnabledFormats(settings).Select(f => new ExportLink(f.ButtonText, f.Key)).ToList(),
            CurrentUrl = Request.PathBase + Request.Path + Request.QueryString,
        };

        return View($"{LinkStatusRoutes.ViewRoot}/BrokenLinks/Index.cshtml", model);
    }

    /// <summary>All rows for the current filter and sort, not just the current page (spec §6.2).</summary>
    [HttpGet("export/{format}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Export(string format, [FromQuery] ReportParameters parameters)
    {
        var settings = options.Value;
        var exporter = EnabledFormats(settings).FirstOrDefault(f => string.Equals(f.Key, format, StringComparison.OrdinalIgnoreCase));
        if (exporter is null)
        {
            return NotFound();
        }

        var query = BuildQuery(parameters, settings) with { Page = 1, PageSize = int.MaxValue, AbsoluteEditUrls = true };
        var report = service.GetReport(query);
        if (report.OverLimit)
        {
            return Redirect(Url.Content("~/" + LinkStatusRoutes.Base));
        }

        var table = ExportTableBuilder.Build(report);
        var stream = new MemoryStream();
        exporter.Write(table, stream);
        stream.Position = 0;

        var fileName = string.Format(CultureInfo.InvariantCulture, Strings.ExportFileName, timeProvider.GetLocalNow(), exporter.Extension);
        return File(stream, exporter.ContentType, fileName);
    }

    [HttpPost("acknowledge")]
    [ValidateAntiForgeryToken]
    public IActionResult Acknowledge([FromForm] AcknowledgeForm form)
    {
        if (!options.Value.Features.Acknowledge)
        {
            return NotFound();
        }

        if (form.TryGetKey(out var key))
        {
            acknowledgements.Save(new Acknowledgement(key, form.Status, form.FirstBrokenValue, User.Identity?.Name, timeProvider.GetUtcNow().UtcDateTime));
        }

        return BackTo(form.ReturnUrl);
    }

    [HttpPost("unacknowledge")]
    [ValidateAntiForgeryToken]
    public IActionResult Unacknowledge([FromForm] AcknowledgeForm form)
    {
        if (!options.Value.Features.Acknowledge)
        {
            return NotFound();
        }

        if (form.TryGetKey(out var key))
        {
            acknowledgements.Remove(key);
        }

        return BackTo(form.ReturnUrl);
    }

    private IEnumerable<IExportFormat> EnabledFormats(LinkStatusOptions settings) =>
        exportFormats
            .Where(f => f.Key switch
            {
                "csv" => settings.Features.ExportCsv,
                "xlsx" => settings.Features.ExportExcel,
                _ => true,
            })
            .DistinctBy(f => f.Key, StringComparer.OrdinalIgnoreCase);

    /// <summary>Back to the report with the same filters; only local URLs inside the tool are followed.</summary>
    private IActionResult BackTo(string? returnUrl)
    {
        var home = Url.Content("~/" + LinkStatusRoutes.Base);
        return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) && returnUrl.StartsWith(home, StringComparison.OrdinalIgnoreCase)
            ? LocalRedirect(returnUrl)
            : Redirect(home);
    }

    private static BrokenLinkQuery BuildQuery(ReportParameters p, LinkStatusOptions settings) => new()
    {
        Status = p.Status,
        Host = string.IsNullOrWhiteSpace(p.Host) ? null : p.Host.Trim(),
        PageSearch = string.IsNullOrWhiteSpace(p.Q) ? null : p.Q.Trim(),
        OlderThanDays = p.Older is { } days && BrokenLinkQuery.BrokenForDays.Contains(days) ? days : null,
        Language = string.IsNullOrWhiteSpace(p.Lang) ? null : p.Lang.Trim(),
        PublishedOnly = p.Published ?? settings.PublishedOnlyByDefault,
        AcknowledgedOnly = settings.Features.Acknowledge && p.Ack == true,
        Sort = Enum.TryParse<BrokenLinkSort>(p.Sort, ignoreCase: true, out var parsed) ? parsed : BrokenLinkSort.BrokenSince,
        Descending = p.Desc,
        Page = Math.Max(1, p.Page),
        PageSize = p.Size is { } s && settings.PageSizes.Contains(s) ? s : settings.DefaultPageSize,
    };
}

/// <summary>Query-string parameters of the report and its exports.</summary>
public sealed class ReportParameters
{
    public int? Status { get; set; }
    public string? Host { get; set; }
    public string? Q { get; set; }
    public int? Older { get; set; }
    public string? Lang { get; set; }
    public bool? Published { get; set; }
    public bool? Ack { get; set; }
    public string? Sort { get; set; }
    public bool Desc { get; set; }
    public int Page { get; set; } = 1;
    public int? Size { get; set; }
}

/// <summary>Posted by the Acknowledge/Undo buttons (spec §6.4).</summary>
public sealed class AcknowledgeForm
{
    public string? Url { get; set; }
    public string? Owner { get; set; }
    public string? Lang { get; set; }
    public int Status { get; set; }

    /// <summary>The link's FirstDateBroken as round-trip text ("o"), so a later re-break isn't hidden (spec §11.35).</summary>
    public string? FirstBroken { get; set; }

    public string? ReturnUrl { get; set; }

    internal DateTime? FirstBrokenValue =>
        DateTime.TryParse(FirstBroken, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value) ? value : null;

    internal bool TryGetKey(out AcknowledgementKey key)
    {
        key = default;
        if (string.IsNullOrEmpty(Url) || Url.Length > 4000 || !ContentReference.TryParse(Owner, out var owner) || ContentReference.IsNullOrEmpty(owner))
        {
            return false;
        }

        key = AcknowledgementKey.Create(Url, owner, string.IsNullOrWhiteSpace(Lang) ? null : Lang);
        return true;
    }
}

/// <summary>An export button.</summary>
public sealed record ExportLink(string Text, string Key);
