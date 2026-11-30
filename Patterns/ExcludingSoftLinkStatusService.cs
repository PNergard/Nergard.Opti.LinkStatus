using EPiServer.Core;
using EPiServer.DataAbstraction;
using Microsoft.Extensions.Logging;

namespace Nergard.Opti.LinkStatus.Patterns;

/// <summary>
/// Runtime exclusion (spec §11.9, §11.37) wrapped around Optimizely's <see cref="IContentSoftLinkStatusService"/>.
/// The Link Validation job reads and writes through this service (LinkValidationRunner → LinkRepository →
/// IContentSoftLinkStatusService, EPiServer.LinkAnalyzer 13.1.0), and so do the built-in report and the
/// dashboard gadget. Stateless: patterns come from <see cref="ExcludePatternMatcher"/> on every call, and the
/// short-lived filtered list lives in the singleton <see cref="FilteredBrokenLinkCache"/>.
/// </summary>
internal sealed class ExcludingSoftLinkStatusService(
    IContentSoftLinkStatusService inner,
    ExcludePatternMatcher matcher,
    FilteredBrokenLinkCache cache,
    TimeProvider timeProvider,
    ILogger<ExcludingSoftLinkStatusService> logger) : IContentSoftLinkStatusService
{
    private const int ReadBatchSize = 1000;

    /// <summary>
    /// Drops excluded links before the job sees them and saves them once as "not broken" (status null,
    /// which takes a link out of Optimizely's broken set). Saving moves LastCheckedDate past the job's
    /// start, so the next inner call returns other links; the loop continues until a batch has links left
    /// to check, the queue is empty, or a save fails (the only case without progress). The job stops only
    /// on an empty list (LinkValidationRunner.GetNextBatchOfLinks).
    /// </summary>
    public IList<SoftLink> GetUncheckedLinks(DateTime lastCheckedDate, TimeSpan ignoreWorkingLinksInterval, int maxNumberOfLinks)
    {
        if (!matcher.HasPatterns)
        {
            return inner.GetUncheckedLinks(lastCheckedDate, ignoreWorkingLinksInterval, maxNumberOfLinks);
        }

        while (true)
        {
            var batch = inner.GetUncheckedLinks(lastCheckedDate, ignoreWorkingLinksInterval, maxNumberOfLinks);
            if (batch.Count == 0)
            {
                return batch;
            }

            var remaining = new List<SoftLink>(batch.Count);
            var excluded = new List<SoftLink>();
            foreach (var link in batch)
            {
                (matcher.IsExcluded(link.Url) ? excluded : remaining).Add(link);
            }

            if (excluded.Count == 0)
            {
                return batch;
            }

            if (!MarkExcluded(excluded) || remaining.Count > 0)
            {
                return remaining;
            }
        }
    }

    /// <summary>Never lets the job store a broken status for a link that a pattern now excludes.</summary>
    public void SaveLinkStatus(IEnumerable<SoftLink> links)
    {
        if (!matcher.HasPatterns)
        {
            inner.SaveLinkStatus(links);
            return;
        }

        var list = links.ToList();
        foreach (var link in list.Where(l => l.HttpStatusCode is not null && matcher.IsExcluded(l.Url)))
        {
            link.HttpStatusCode = null;
            link.FirstDateBroken = null;
        }

        inner.SaveLinkStatus(list);
    }

    /// <summary>Filters matches out so a new pattern takes effect before the next job run.</summary>
    public IEnumerable<SoftLink> GetBrokenLinks(ContentReference root, int skipCount, int maxResults)
    {
        if (!matcher.HasPatterns)
        {
            return inner.GetBrokenLinks(root, skipCount, maxResults);
        }

        return NotExcluded(root).Skip(Math.Max(0, skipCount)).Take(Math.Max(0, maxResults)).ToList();
    }

    public int GetBrokenLinksCount(ContentReference root) =>
        matcher.HasPatterns ? NotExcluded(root).Count : inner.GetBrokenLinksCount(root);

    private IReadOnlyList<SoftLink> NotExcluded(ContentReference root) =>
        cache.Get(root, matcher.Version, () =>
        {
            var result = new List<SoftLink>();
            for (var skip = 0; ; skip += ReadBatchSize)
            {
                var batch = inner.GetBrokenLinks(root, skip, ReadBatchSize).ToList();
                result.AddRange(batch.Where(link => !matcher.IsExcluded(link.Url)));
                if (batch.Count < ReadBatchSize)
                {
                    return result;
                }
            }
        });

    private bool MarkExcluded(List<SoftLink> links)
    {
        var now = timeProvider.GetLocalNow().DateTime;
        foreach (var link in links)
        {
            link.HttpStatusCode = null;
            link.FirstDateBroken = null;
            link.LastCheckedDate = now;
        }

        try
        {
            inner.SaveLinkStatus(links);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Link status: could not save {Count} excluded links.", links.Count);
            return false;
        }
    }
}
