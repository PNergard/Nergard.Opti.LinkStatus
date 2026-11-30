using EPiServer.Core;
using EPiServer.DataAbstraction;

namespace Nergard.Opti.LinkStatus.Patterns;

/// <summary>
/// A few seconds of memory for the decorator's filtered broken-link list, per root. Optimizely's report
/// and gadget call count then page, and our report reads once; with the cache that is one database read
/// instead of several. Keyed on <see cref="ExcludePatternMatcher.Version"/>, so a pattern change on this
/// server is visible at once. Singleton; the decorator itself stays stateless. Callers share the
/// returned <see cref="SoftLink"/> objects and must not mutate them. At most <see cref="MaxRoots"/> roots are kept.
/// </summary>
internal sealed class FilteredBrokenLinkCache(TimeProvider timeProvider)
{
    private const int MaxRoots = 16;
    private static readonly TimeSpan TimeToLive = TimeSpan.FromSeconds(5);
    private readonly Lock _lock = new();
    private readonly Dictionary<ContentReference, Entry> _entries = [];

    public IReadOnlyList<SoftLink> Get(ContentReference root, int version, Func<List<SoftLink>> load)
    {
        var now = timeProvider.GetUtcNow();
        lock (_lock)
        {
            if (_entries.TryGetValue(root, out var entry) && entry.Version == version && now - entry.LoadedAt < TimeToLive)
            {
                return entry.Links;
            }
        }

        var links = load();
        lock (_lock)
        {
            // Expired entries go first; the built-in report lets editors pick any root.
            foreach (var key in _entries.Where(e => now - e.Value.LoadedAt >= TimeToLive).Select(e => e.Key).ToList())
            {
                _entries.Remove(key);
            }

            if (_entries.Count >= MaxRoots)
            {
                _entries.Remove(_entries.MinBy(e => e.Value.LoadedAt).Key);
            }

            _entries[root] = new Entry(links, version, now);
        }

        return links;
    }

    private sealed record Entry(List<SoftLink> Links, int Version, DateTimeOffset LoadedAt);
}
