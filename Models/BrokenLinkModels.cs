using EPiServer.Core;

namespace Nergard.Opti.LinkStatus.Models;

/// <summary>Sortable report columns (spec §6.2).</summary>
public enum BrokenLinkSort
{
    BrokenSince,
    Status,
    Page,
    LastChecked,
}

/// <summary>Report filter, sort and paging (spec §7.1). Bound from the query string.</summary>
public sealed record BrokenLinkQuery
{
    /// <summary>Host filter value for relative links on the site itself (they have no host).</summary>
    public const string InternalHost = "-";

    /// <summary>The "Broken for" choices; other values are ignored (spec §6.2).</summary>
    public static readonly IReadOnlyList<int> BrokenForDays = [7, 30, 90];

    public int? Status { get; init; }
    public string? Host { get; init; }
    public string? PageSearch { get; init; }
    public int? OlderThanDays { get; init; }
    public string? Language { get; init; }
    public bool PublishedOnly { get; init; } = true;

    /// <summary>Show only acknowledged links, with a marker; off shows only unacknowledged ones (spec §6.4).</summary>
    public bool AcknowledgedOnly { get; init; }

    /// <summary>Only links under this content (Optimizely's tree query); null = the whole site.</summary>
    public ContentReference? Root { get; init; }

    /// <summary>Absolute edit URLs (for exports and mails); relative by default.</summary>
    public bool AbsoluteEditUrls { get; init; }

    /// <summary>Only links owned by these content items (used by <c>ILinkStatusQuery</c>); null = all.</summary>
    public IReadOnlyCollection<ContentReference>? Owners { get; init; }

    public BrokenLinkSort Sort { get; init; } = BrokenLinkSort.BrokenSince;
    public bool Descending { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 50;

    /// <summary>True when any filter (not sort or paging) narrows the result.</summary>
    public bool HasFilters =>
        Status is not null || !string.IsNullOrWhiteSpace(Host) || !string.IsNullOrWhiteSpace(PageSearch)
        || OlderThanDays is not null || !string.IsNullOrWhiteSpace(Language);
}

/// <summary>One broken link row (spec §7.1).</summary>
public sealed record BrokenLink
{
    public required long SoftLinkId { get; init; }
    public required string Url { get; init; }
    public required string Host { get; init; }
    public int HttpStatus { get; init; }
    public required ContentReference OwnerContent { get; init; }
    public string? OwnerLanguage { get; init; }
    public required string OwnerName { get; init; }
    public bool OwnerIsSharedBlock { get; init; }
    public bool OwnerPublished { get; init; }
    public DateTime? FirstDateBroken { get; init; }
    public DateTime? LastChecked { get; init; }

    /// <summary>Resolved link text (spec §6.2.1); null when unresolvable.</summary>
    public string? LinkText { get; init; }

    /// <summary>Where the link sits, e.g. "Main body" or "Teaser › Link".</summary>
    public string? Location { get; init; }

    /// <summary>How many times the URL occurs in the property (≥ 2 adds "(N links)").</summary>
    public int Occurrences { get; init; } = 1;

    /// <summary>For shared blocks: number of distinct pages using the block (spec §11.16).</summary>
    public int UsedOnCount { get; init; }

    /// <summary>Edit-mode URL for the owner.</summary>
    public string? EditUrl { get; init; }

    /// <summary>Acknowledged with the link's current status (spec §11.35).</summary>
    public bool Acknowledged { get; init; }

    /// <summary>Custom column values, in column order (spec §6.2.2).</summary>
    public IReadOnlyList<string?> ColumnValues { get; init; } = [];
}

/// <summary>A select option for a filter.</summary>
public sealed record FilterOption(string Value, string Text);

/// <summary>The report for one request.</summary>
public sealed record BrokenLinkReport
{
    public required BrokenLinkQuery Query { get; init; }

    /// <summary>True when the total exceeds <see cref="LinkStatusOptions.MaxBrokenLinks"/>; nothing else is loaded.</summary>
    public bool OverLimit { get; init; }

    /// <summary>Total broken links on the site before filtering (from the count query).</summary>
    public int SiteTotal { get; init; }

    public int Limit { get; init; }

    public IReadOnlyList<BrokenLink> Items { get; init; } = [];

    /// <summary>Rows matching the filters, across all pages.</summary>
    public int TotalCount { get; init; }

    /// <summary>Rows before any filter (including "Published pages only").</summary>
    public int UnfilteredCount { get; init; }

    /// <summary>Rows hidden only because they are acknowledged (or would be, with the filters).</summary>
    public int AcknowledgedCount { get; init; }

    /// <summary>Acknowledged rows before any filter, so empty views can tell "none acknowledged" and "all acknowledged" apart.</summary>
    public int AcknowledgedTotal { get; init; }

    /// <summary>Distinct owners among the matching rows.</summary>
    public int DistinctPages { get; init; }

    public IReadOnlyList<FilterOption> StatusOptions { get; init; } = [];
    public IReadOnlyList<FilterOption> HostOptions { get; init; } = [];

    /// <summary>Empty when the site has one enabled language (spec §11.36).</summary>
    public IReadOnlyList<FilterOption> LanguageOptions { get; init; } = [];

    public IReadOnlyList<string> ColumnHeaders { get; init; } = [];

    public int PageCount => Query.PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling(TotalCount / (double)Query.PageSize));
}
