using System.Globalization;
using EPiServer;
using EPiServer.Core;
using EPiServer.DataAbstraction;
using EPiServer.Web.Routing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nergard.Opti.LinkStatus.Acknowledgements;
using Nergard.Opti.LinkStatus.Columns;
using Nergard.Opti.LinkStatus.Filters;
using Nergard.Opti.LinkStatus.LinkText;
using Nergard.Opti.LinkStatus.Models;
using Nergard.Opti.LinkStatus.Resources;

namespace Nergard.Opti.LinkStatus.Services;

/// <summary>
/// Reads every broken link through the public <see cref="IContentSoftLinkStatusService"/> (spec §11.40),
/// then filters, sorts and pages in memory. Optimizely's own query has no filter or sort beyond
/// paging by row id (embedded SQL <c>netSoftLinksGetBroken</c>, 13.1.0), and "broken" there means a
/// non-null status other than 200, so every row here has a status.
/// </summary>
internal sealed class LinkStatusService(
    IContentSoftLinkStatusService statusService,
    IContentLoader contentLoader,
    IContentRepository contentRepository,
    IPublishedStateAssessor publishedStateAssessor,
    ILanguageBranchRepository languageBranches,
    EditUrlResolver editUrlResolver,
    LinkLocator linkLocator,
    IEnumerable<ILinkStatusColumn> diColumns,
    IEnumerable<IBrokenLinkFilter> hostFilters,
    IAcknowledgementStore acknowledgements,
    IOptions<LinkStatusOptions> options,
    TimeProvider timeProvider,
    ILogger<LinkStatusService> logger) : ILinkStatusService
{
    private const int ReadMargin = 100;
    private const int LoadBatchSize = 500;

    public BrokenLinkReport GetReport(BrokenLinkQuery query)
    {
        var settings = options.Value;
        var root = ContentReference.IsNullOrEmpty(query.Root) ? ContentReference.RootPage : query.Root.ToReferenceWithoutVersion();
        var siteTotal = statusService.GetBrokenLinksCount(root);

        if (siteTotal > settings.MaxBrokenLinks)
        {
            return new BrokenLinkReport { Query = query, OverLimit = true, SiteTotal = siteTotal, Limit = settings.MaxBrokenLinks };
        }

        var links = ReadAll(root, siteTotal);
        if (query.Owners is { } wanted)
        {
            // Narrow before loading owners, so a per-page query doesn't load the whole site.
            var ids = wanted.Select(o => o.ToReferenceWithoutVersion()).ToHashSet();
            links = links.Where(l => ids.Contains(l.OwnerContentLink.ToReferenceWithoutVersion())).ToList();
        }

        var owners = LoadOwners(links);
        var filters = hostFilters.ToList();
        var acks = settings.Features.Acknowledge ? acknowledgements.GetAll() : null;
        var rows = new List<Row>(links.Count);

        foreach (var link in links)
        {
            if (!owners.TryGetValue(OwnerKey.For(link), out var owner))
            {
                continue; // owner deleted, in the waste basket, or missing in that language
            }

            if (!IncludedByHost(filters, link, owner.Content))
            {
                continue; // host rule (IBrokenLinkFilter); applied first so counts and options agree
            }

            var status = link.HttpStatusCode is { } code ? (int)code : 0;
            var acknowledged = acks is not null
                && acks.TryGetValue(AcknowledgementKey.Create(link.Url, owner.Content.ContentLink, link.OwnerLanguage?.Name), out var ack)
                && ack.AppliesTo(status, link.FirstDateBroken);

            rows.Add(new Row(link, owner.Content, owner.Published, HostOf(link.Url), acknowledged));
        }

        // Filter options come from everything that could be shown, so the dropdowns stay stable.
        var statusOptions = rows
            .Select(r => r.Status)
            .Distinct()
            .Order()
            .Select(s => new FilterOption(s.ToString(CultureInfo.InvariantCulture), StatusText.Long(s)))
            .ToList();
        var hostOptions = rows
            .Select(r => r.Host)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .Select(h => h.Length == 0
                ? new FilterOption(BrokenLinkQuery.InternalHost, Strings.HostInternal)
                : new FilterOption(h, h))
            .ToList();

        var filtered = Filter(rows, query).ToList();
        var sorted = Sort(filtered, query);
        var pageCount = Math.Max(1, (int)Math.Ceiling(filtered.Count / (double)query.PageSize));
        var effective = query with { Page = Math.Clamp(query.Page, 1, pageCount) };
        var pageRows = sorted.Skip((effective.Page - 1) * effective.PageSize).Take(effective.PageSize).ToList();

        var context = new RowContext(settings.Columns.Items.Concat(diColumns).ToList(), settings.Features.LinkText, query.AbsoluteEditUrls);

        return new BrokenLinkReport
        {
            Query = effective,
            SiteTotal = siteTotal,
            Limit = settings.MaxBrokenLinks,
            TotalCount = filtered.Count,
            UnfilteredCount = rows.Count,
            AcknowledgedCount = Filter(rows, query with { AcknowledgedOnly = true }).Count(r => r.Acknowledged),
            AcknowledgedTotal = rows.Count(r => r.Acknowledged),
            DistinctPages = filtered.Select(r => r.Owner.ContentLink.ToReferenceWithoutVersion()).Distinct().Count(),
            Items = pageRows.Select(r => ToBrokenLink(r, context)).ToList(),
            StatusOptions = statusOptions,
            HostOptions = hostOptions,
            LanguageOptions = LanguageOptions(),
            ColumnHeaders = context.Columns.Select(c => c.Header).ToList(),
        };
    }

    /// <summary>
    /// One call for everything: <paramref name="expected"/> is already capped by MaxBrokenLinks, and a
    /// single call lets the exclusion decorator filter in one pass (paging through it would re-read from
    /// the start on every page). A small margin covers links that broke between the count and the read.
    /// </summary>
    private List<SoftLink> ReadAll(ContentReference root, int expected)
    {
        if (expected <= 0)
        {
            return [];
        }

        var seen = new HashSet<long>();
        return statusService.GetBrokenLinks(root, 0, expected + ReadMargin)
            .Where(l => seen.Add(l.Id))
            .ToList();
    }

    private Dictionary<OwnerKey, Owner> LoadOwners(List<SoftLink> links)
    {
        var result = new Dictionary<OwnerKey, Owner>();

        foreach (var group in links.Select(OwnerKey.For).Distinct().GroupBy(k => k.Language))
        {
            // Specific, not FallbackWithMaster: the fallback returns the master version when this
            // language is unpublished, which would mark the row published and resolve the wrong text.
            var loaderOptions = new LoaderOptions
            {
                group.Key is null
                    ? LanguageLoaderOption.MasterLanguage()
                    : LanguageLoaderOption.Specific(CultureInfo.GetCultureInfo(group.Key)),
            };

            foreach (var chunk in group.Chunk(LoadBatchSize))
            {
                foreach (var content in contentLoader.GetItems(chunk.Select(k => k.Content), loaderOptions))
                {
                    if (content.IsDeleted)
                    {
                        continue;
                    }

                    var key = new OwnerKey(content.ContentLink.ToReferenceWithoutVersion(), group.Key);
                    result[key] = new Owner(content, publishedStateAssessor.IsPublished(content, PublishedStateCondition.None));
                }
            }
        }

        // A non-localizable owner (media, non-localizable block) can carry a language on its soft link.
        // If the language-specific load skipped it, take the master version, but only for content that
        // has no language versions; a localizable page missing in that language stays out.
        var missing = links.Select(OwnerKey.For).Distinct().Where(k => k.Language is not null && !result.ContainsKey(k)).ToList();
        foreach (var chunk in missing.Chunk(LoadBatchSize))
        {
            var byContent = chunk.ToLookup(k => k.Content);
            foreach (var content in contentLoader.GetItems(chunk.Select(k => k.Content).Distinct(), new LoaderOptions { LanguageLoaderOption.MasterLanguage() }))
            {
                if (content.IsDeleted || content is ILocalizable)
                {
                    continue;
                }

                var owner = new Owner(content, publishedStateAssessor.IsPublished(content, PublishedStateCondition.None));
                foreach (var key in byContent[content.ContentLink.ToReferenceWithoutVersion()])
                {
                    result[key] = owner;
                }
            }
        }

        return result;
    }

    private bool IncludedByHost(List<IBrokenLinkFilter> filters, SoftLink link, IContent owner)
    {
        foreach (var filter in filters)
        {
            try
            {
                if (!filter.Include(link, owner))
                {
                    return false;
                }
            }
            catch (Exception ex)
            {
                // A broken host rule must not hide everything or break the report: keep the link.
                logger.LogWarning(ex, "Link status: IBrokenLinkFilter {Filter} threw; the link is kept.", filter.GetType().Name);
            }
        }

        return true;
    }

    private IEnumerable<Row> Filter(IEnumerable<Row> rows, BrokenLinkQuery query)
    {
        if (query.Owners is { } owners)
        {
            var set = owners.Select(o => o.ToReferenceWithoutVersion()).ToHashSet();
            rows = rows.Where(r => set.Contains(r.Owner.ContentLink.ToReferenceWithoutVersion()));
        }

        if (query.PublishedOnly)
        {
            rows = rows.Where(r => r.Published);
        }

        // Acknowledged links are their own list (spec §6.4): the default view hides them, "ack" shows only them.
        rows = query.AcknowledgedOnly ? rows.Where(r => r.Acknowledged) : rows.Where(r => !r.Acknowledged);

        if (query.Status is { } status)
        {
            rows = rows.Where(r => r.Status == status);
        }

        if (query.Host == BrokenLinkQuery.InternalHost)
        {
            rows = rows.Where(r => r.Host.Length == 0);
        }
        else if (!string.IsNullOrWhiteSpace(query.Host))
        {
            rows = rows.Where(r => string.Equals(r.Host, query.Host, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query.PageSearch))
        {
            var search = query.PageSearch.Trim();
            rows = rows.Where(r => r.Owner.Name?.Contains(search, StringComparison.CurrentCultureIgnoreCase) == true);
        }

        if (query.OlderThanDays is { } days)
        {
            var cutoff = timeProvider.GetUtcNow().UtcDateTime.AddDays(-days);
            rows = rows.Where(r => r.Link.FirstDateBroken is { } since && Dates.ToUtc(since) <= cutoff);
        }

        // Non-localizable owners (blocks/media without a language) have no language and drop out here.
        if (!string.IsNullOrWhiteSpace(query.Language))
        {
            rows = rows.Where(r => string.Equals(r.Link.OwnerLanguage?.Name, query.Language, StringComparison.OrdinalIgnoreCase));
        }

        return rows;
    }

    private static IEnumerable<Row> Sort(List<Row> rows, BrokenLinkQuery query)
    {
        // Broken links always have a status; FirstDateBroken can be missing on old data, so nulls go last.
        IOrderedEnumerable<Row> ordered = query.Sort switch
        {
            BrokenLinkSort.Status => rows.OrderByDirection(r => r.Status, query.Descending),
            BrokenLinkSort.Page => rows.OrderByDirection(r => r.Owner.Name ?? string.Empty, query.Descending, StringComparer.CurrentCultureIgnoreCase),
            BrokenLinkSort.LastChecked => rows.OrderBy(r => r.Link.LastCheckedDate is null).ThenByDirection(r => r.Link.LastCheckedDate ?? DateTime.MinValue, query.Descending),
            _ => rows.OrderBy(r => r.Link.FirstDateBroken is null).ThenByDirection(r => r.Link.FirstDateBroken ?? DateTime.MinValue, query.Descending),
        };

        return ordered.ThenBy(r => r.Link.Id);
    }

    private BrokenLink ToBrokenLink(Row row, RowContext context)
    {
        var link = row.Link;
        var location = linkLocator.Locate(row.Owner, link, context.ResolveText);
        var isSharedBlock = row.Owner is BlockData;
        var ownerLink = row.Owner.ContentLink.ToReferenceWithoutVersion();

        return new BrokenLink
        {
            SoftLinkId = link.Id,
            Url = link.Url,
            Host = row.Host,
            HttpStatus = row.Status,
            OwnerContent = ownerLink,
            OwnerLanguage = link.OwnerLanguage?.Name,
            OwnerName = string.IsNullOrWhiteSpace(row.Owner.Name) ? Strings.Untitled : row.Owner.Name,
            OwnerIsSharedBlock = isSharedBlock,
            OwnerPublished = row.Published,
            FirstDateBroken = link.FirstDateBroken,
            LastChecked = link.LastCheckedDate,
            LinkText = location.Text,
            Location = location.Location,
            Occurrences = location.Occurrences,
            UsedOnCount = isSharedBlock ? UsedOnPages(ownerLink, context) : 0,
            EditUrl = EditUrl(ownerLink, link.OwnerLanguage, context.AbsoluteEditUrls),
            Acknowledged = row.Acknowledged,
            ColumnValues = ColumnValues(row.Owner, context),
        };
    }

    private List<string?> ColumnValues(IContent owner, RowContext context)
    {
        var columns = context.Columns;
        var values = new List<string?>(columns.Count);
        for (var i = 0; i < columns.Count; i++)
        {
            try
            {
                values.Add(columns[i].GetValue(owner));
            }
            catch (Exception ex)
            {
                values.Add(Strings.ColumnFailed);
                if (context.FailedColumns.Add(i))
                {
                    logger.LogWarning(ex, "Link status: custom column \"{Header}\" threw.", columns[i].Header);
                }
            }
        }

        return values;
    }

    /// <summary>Distinct pages (not other blocks or folders) that use a shared block; cached per request.</summary>
    private int UsedOnPages(ContentReference block, RowContext context)
    {
        if (context.UsedOn.TryGetValue(block, out var cached))
        {
            return cached;
        }

        var count = 0;
        try
        {
            var ownerIds = contentRepository.GetReferencesToContent(block, false)
                .Select(r => r.OwnerID?.ToReferenceWithoutVersion())
                .Where(r => !ContentReference.IsNullOrEmpty(r))
                .Distinct()
                .ToList();

            if (ownerIds.Count > 0)
            {
                count = contentLoader.GetItems(ownerIds!, new LoaderOptions { LanguageLoaderOption.MasterLanguage() })
                    .Count(c => c is PageData && !c.IsDeleted);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Link status: could not read references to {Block}.", block);
        }

        context.UsedOn[block] = count;
        return count;
    }

    private string? EditUrl(ContentReference content, CultureInfo? language, bool absolute)
    {
        try
        {
            // ForceHost gives an absolute URL ("links in e-mails" per EditUrlArguments) for exports and mails.
            return editUrlResolver.GetEditViewUrl(content, new EditUrlArguments { Language = language, ForceHost = absolute })?.ToString();
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Link status: no edit URL for {Content}.", content);
            return null;
        }
    }

    private List<FilterOption> LanguageOptions()
    {
        var enabled = languageBranches.ListEnabled();
        return enabled.Count > 1
            ? enabled.Select(l => new FilterOption(l.Culture.Name, l.Name)).ToList()
            : [];
    }

    private static string HostOf(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? uri.Host
            : string.Empty;

    private sealed record Row(SoftLink Link, IContent Owner, bool Published, string Host, bool Acknowledged)
    {
        public int Status { get; } = Link.HttpStatusCode is { } code ? (int)code : 0;
    }

    private sealed record Owner(IContent Content, bool Published);

    /// <summary>Per-request state for building the displayed rows.</summary>
    private sealed record RowContext(List<ILinkStatusColumn> Columns, bool ResolveText, bool AbsoluteEditUrls)
    {
        public HashSet<int> FailedColumns { get; } = [];
        public Dictionary<ContentReference, int> UsedOn { get; } = [];
    }

    /// <summary>Owner key. Soft link owners come from the database by id only (ContentSoftLinkDB.ReadSoftLink, 13.1.0).</summary>
    private readonly record struct OwnerKey(ContentReference Content, string? Language)
    {
        public static OwnerKey For(SoftLink link) => new(link.OwnerContentLink.ToReferenceWithoutVersion(), link.OwnerLanguage?.Name);
    }
}

internal static class OrderingExtensions
{
    public static IOrderedEnumerable<T> OrderByDirection<T, TKey>(this IEnumerable<T> source, Func<T, TKey> key, bool descending, IComparer<TKey>? comparer = null) =>
        descending ? source.OrderByDescending(key, comparer) : source.OrderBy(key, comparer);

    public static IOrderedEnumerable<T> ThenByDirection<T, TKey>(this IOrderedEnumerable<T> source, Func<T, TKey> key, bool descending) =>
        descending ? source.ThenByDescending(key) : source.ThenBy(key);
}
