using System.Globalization;
using Microsoft.AspNetCore.WebUtilities;
using Nergard.Opti.LinkStatus.Resources;

namespace Nergard.Opti.LinkStatus.Models;

/// <summary>View model for the Broken links view: the report plus URL helpers for links that keep the query.</summary>
public sealed class BrokenLinksViewModel(BrokenLinkReport report, LinkStatusOptions options, DateTime utcNow, string baseUrl)
{
    public BrokenLinkReport Report { get; } = report;
    public BrokenLinkQuery Query => Report.Query;
    public IReadOnlyList<int> PageSizes { get; } = options.PageSizes;
    public IReadOnlyList<int> BrokenForDays => BrokenLinkQuery.BrokenForDays;
    public DateTime UtcNow { get; } = utcNow;

    /// <summary>The tool's URL including any PathBase.</summary>
    public string BaseUrl { get; } = baseUrl;

    /// <summary>Patterns view URL; null when the ExcludePatterns feature is off.</summary>
    public string? PatternsUrl { get; init; }

    /// <summary>Whether the user may create patterns ("Exclude…" on rows).</summary>
    public bool CanEditPatterns { get; init; }

    /// <summary>Whether rows get Acknowledge/Undo (Features.Acknowledge).</summary>
    public bool CanAcknowledge { get; init; }

    /// <summary>Enabled export formats, in registration order.</summary>
    public IReadOnlyList<Nergard.Opti.LinkStatus.Controllers.ExportLink> ExportFormats { get; init; } = [];

    /// <summary>This page's URL, posted back by Acknowledge so the user returns to the same view.</summary>
    public string CurrentUrl { get; init; } = string.Empty;

    public string AcknowledgeUrl => BaseUrl + "/acknowledge";
    public string UnacknowledgeUrl => BaseUrl + "/unacknowledge";

    /// <summary>Export link with the current filter and sort (all rows).</summary>
    public string ExportUrl(string key) => Build(Query with { Page = 1 }, $"{BaseUrl}/export/{Uri.EscapeDataString(key)}");

    /// <summary>True when the table has an actions column.</summary>
    public bool HasActions => CanEditPatterns || CanAcknowledge;

    /// <summary>"Exclude…" for a row: a new pattern pre-filled for the link's domain.</summary>
    public string? ExcludeUrl(BrokenLink link) =>
        CanEditPatterns && PatternsUrl is not null && link.Host.Length > 0
            ? QueryHelpers.AddQueryString(PatternsUrl, new Dictionary<string, string?> { ["new"] = "true", ["host"] = link.Host })
            : null;

    public int FirstRow => Report.TotalCount == 0 ? 0 : ((Query.Page - 1) * Query.PageSize) + 1;
    public int LastRow => Math.Min(Query.Page * Query.PageSize, Report.TotalCount);
    public bool HasPrevious => Query.Page > 1;
    public bool HasNext => Query.Page < Report.PageCount;

    /// <summary>Default view is empty because every broken link is acknowledged (not because of the filters).</summary>
    public bool IsAllAcknowledged => Report.TotalCount == 0 && !Query.AcknowledgedOnly
        && Report.AcknowledgedTotal > 0 && Report.AcknowledgedTotal == Report.UnfilteredCount;

    /// <summary>"Only acknowledged" is on but nothing is acknowledged at all (not because of the filters).</summary>
    public bool IsNoneAcknowledged => Report.TotalCount == 0 && Query.AcknowledgedOnly && Report.AcknowledgedTotal == 0;

    /// <summary>True when there are broken links but the filters (incl. "Published pages only") hide them all.</summary>
    public bool IsNarrowed => Report.TotalCount == 0 && Report.UnfilteredCount > 0 && !IsAllAcknowledged && !IsNoneAcknowledged;

    /// <summary>The acknowledged list with the current filters, offered when every link is acknowledged.</summary>
    public string AcknowledgedUrl => Build(Query with { AcknowledgedOnly = true, Page = 1 });

    /// <summary>Clears every filter, and also "Published pages only" when that is all that hides the rows.</summary>
    public string ClearAllUrl => Build(Query with
    {
        Status = null, Host = null, PageSearch = null, OlderThanDays = null, Language = null, Page = 1,
        // "Published pages only" is cleared only when it is what hides the rows, not when
        // acknowledgements alone explain the empty result.
        PublishedOnly = Query.PublishedOnly && (Query.HasFilters || Report.AcknowledgedCount > 0),
        AcknowledgedOnly = Query.AcknowledgedOnly, // the acknowledged list is its own view, not a filter to clear
    });

    public string CountText => Report.TotalCount switch
    {
        0 => Strings.CountZero,
        1 => Strings.CountOne,
        _ when Report.DistinctPages == 1 => string.Format(CultureInfo.CurrentCulture, Strings.CountManyOnePage, Report.TotalCount),
        _ => string.Format(CultureInfo.CurrentCulture, Strings.CountMany, Report.TotalCount, Report.DistinctPages),
    };

    /// <summary>"Broken links, sorted by broken since, oldest first".</summary>
    public string SortCaption => string.Format(CultureInfo.CurrentCulture, Strings.TableCaption, Query.Sort switch
    {
        BrokenLinkSort.Status => Query.Descending ? Strings.SortStatusDesc : Strings.SortStatusAsc,
        BrokenLinkSort.Page => Query.Descending ? Strings.SortPageDesc : Strings.SortPageAsc,
        BrokenLinkSort.LastChecked => Query.Descending ? Strings.SortCheckedDesc : Strings.SortCheckedAsc,
        _ => Query.Descending ? Strings.SortBrokenDesc : Strings.SortBrokenAsc,
    });

    public string PageUrl(int page) => Build(Query with { Page = page });

    /// <summary>Header link: clicking the active column flips direction; another column starts ascending.</summary>
    public string SortUrl(BrokenLinkSort sort) => Build(Query with
    {
        Sort = sort,
        Descending = Query.Sort == sort && !Query.Descending,
        Page = 1,
    });

    public string? AriaSort(BrokenLinkSort sort) =>
        Query.Sort == sort ? (Query.Descending ? "descending" : "ascending") : null;

    /// <summary>Visual arrow only; the view hides it from assistive tech (aria-sort carries the state).</summary>
    public string SortMarker(BrokenLinkSort sort) =>
        Query.Sort == sort ? (Query.Descending ? "↓" : "↑") : string.Empty;

    public static string SortName(BrokenLinkSort sort) => sort switch
    {
        BrokenLinkSort.Status => Strings.ColumnStatus,
        BrokenLinkSort.Page => Strings.ColumnPage,
        BrokenLinkSort.LastChecked => Strings.ColumnLastChecked,
        _ => Strings.ColumnBrokenSince,
    };

    public static string LinkLabel(BrokenLink link)
    {
        var text = link.LinkText ?? string.Empty;
        return link.Occurrences > 1 && text.Length > 0
            ? string.Format(CultureInfo.CurrentCulture, Strings.Occurrences, text, link.Occurrences)
            : text;
    }

    public static string? OwnerDetail(BrokenLink link)
    {
        if (!link.OwnerIsSharedBlock)
        {
            return link.Location;
        }

        var usage = link.UsedOnCount switch
        {
            0 => Strings.SharedBlockUnused,
            1 => Strings.SharedBlockUsedOnOne,
            _ => string.Format(CultureInfo.CurrentCulture, Strings.SharedBlockUsedOn, link.UsedOnCount),
        };

        return string.IsNullOrEmpty(link.Location) ? usage : string.Format(CultureInfo.CurrentCulture, Strings.DetailJoin, link.Location, usage);
    }

    private string Build(BrokenLinkQuery q) => Build(q, BaseUrl);

    private static string Build(BrokenLinkQuery q, string url)
    {
        var values = new Dictionary<string, string?>();
        if (q.Status is { } status) values["status"] = status.ToString(CultureInfo.InvariantCulture);
        if (!string.IsNullOrEmpty(q.Host)) values["host"] = q.Host;
        if (!string.IsNullOrEmpty(q.PageSearch)) values["q"] = q.PageSearch;
        if (q.OlderThanDays is { } older) values["older"] = older.ToString(CultureInfo.InvariantCulture);
        if (!string.IsNullOrEmpty(q.Language)) values["lang"] = q.Language;
        values["published"] = q.PublishedOnly ? "true" : "false";
        if (q.AcknowledgedOnly) values["ack"] = "true";
        if (q.Sort != BrokenLinkSort.BrokenSince) values["sort"] = q.Sort.ToString();
        if (q.Descending) values["desc"] = "true";
        if (q.Page > 1) values["page"] = q.Page.ToString(CultureInfo.InvariantCulture);
        values["size"] = q.PageSize.ToString(CultureInfo.InvariantCulture);
        return QueryHelpers.AddQueryString(url, values);
    }
}
