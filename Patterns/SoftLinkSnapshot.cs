using EPiServer.Core;
using EPiServer.DataAbstraction;
using Microsoft.Extensions.Logging;

namespace Nergard.Opti.LinkStatus.Patterns;

/// <summary>One distinct external URL in the soft link index and the content that links to it.</summary>
public sealed record IndexedUrl(string Url, IReadOnlyList<int> OwnerIds);

/// <summary>
/// A short-lived, in-memory list of every distinct http(s) URL in the soft link index, used by the
/// pattern preview and the per-pattern link counts (spec §11.19). Read through the public
/// <c>IContentSoftLinkRepository.Load(providerName: null, …)</c> paging overload (13.1.0), so typing in the
/// preview never hits the database once the snapshot is warm.
/// </summary>
public sealed class SoftLinkSnapshot(
    IContentSoftLinkRepository softLinks,
    TimeProvider timeProvider,
    ILogger<SoftLinkSnapshot> logger)
{
    private static readonly TimeSpan TimeToLive = TimeSpan.FromMinutes(5);
    private readonly Lock _lock = new();

    private (IReadOnlyList<IndexedUrl> Urls, DateTimeOffset LoadedAt)? _cache;

    public IReadOnlyList<IndexedUrl> Get()
    {
        var now = timeProvider.GetUtcNow();
        lock (_lock)
        {
            if (_cache is { } cached && now - cached.LoadedAt < TimeToLive)
            {
                return cached.Urls;
            }

            var urls = Load();
            _cache = (urls, now);
            return urls;
        }
    }

    private IReadOnlyList<IndexedUrl> Load()
    {
        var byUrl = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);

        try
        {
            // One page with everything: the SQL orders by LastCheckedDate DESC (unstable for NULLs, and the
            // job moves rows while we page), so OFFSET paging could skip rows. Rows end up in memory anyway.
            foreach (var link in softLinks.Load(null, out _, null, 1, int.MaxValue, false))
            {
                var url = link.Url;
                if (string.IsNullOrEmpty(url) || !IsHttp(url) || ContentReference.IsNullOrEmpty(link.OwnerContentLink))
                {
                    continue;
                }

                if (!byUrl.TryGetValue(url, out var owners))
                {
                    owners = [];
                    byUrl[url] = owners;
                }

                owners.Add(link.OwnerContentLink.ID);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Link status: could not read the soft link index for the pattern preview.");
        }

        return byUrl.Select(kv => new IndexedUrl(kv.Key, kv.Value.ToList())).ToList();
    }

    private static bool IsHttp(string url) =>
        url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        || url.StartsWith("//", StringComparison.Ordinal);
}
