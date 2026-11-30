using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Nergard.Opti.LinkStatus.Patterns;

/// <summary>
/// Matches URLs against the enabled patterns (spec §11.9). Singleton with a cached, compiled pattern
/// set: <see cref="Invalidate"/> clears it on this server after a change, and a short time-to-live picks
/// up changes made on other servers. The decorator never caches patterns itself (spec §7.4).
/// </summary>
public sealed class ExcludePatternMatcher(
    IServiceScopeFactory scopeFactory,
    IOptions<LinkStatusOptions> options,
    TimeProvider timeProvider,
    ILogger<ExcludePatternMatcher> logger)
{
    private static readonly TimeSpan TimeToLive = TimeSpan.FromSeconds(30);

    private volatile Snapshot? _snapshot;
    private volatile bool _seeded;
    private int _version;

    /// <summary>Changes whenever patterns change on this server, so dependent caches can key on it.</summary>
    public int Version => Volatile.Read(ref _version);

    /// <summary>True when the feature is on and at least one enabled pattern exists.</summary>
    public bool HasPatterns => Current().Patterns.Count > 0;

    /// <summary>True when any enabled pattern matches <paramref name="url"/>.</summary>
    public bool IsExcluded(string? url)
    {
        if (string.IsNullOrEmpty(url))
        {
            return false;
        }

        foreach (var (pattern, regex) in Current().Patterns)
        {
            if (IsMatch(regex, url, pattern))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Forgets the cached pattern set; the next call reloads it.</summary>
    public void Invalidate()
    {
        _snapshot = null;
        Interlocked.Increment(ref _version);
    }

    /// <summary>Inserts the seed patterns once (spec §11.20). Called by the UI and on first load.</summary>
    public void EnsureSeeded()
    {
        if (_seeded || !options.Value.Features.ExcludePatterns)
        {
            return;
        }

        using var scope = scopeFactory.CreateScope();
        scope.ServiceProvider.GetRequiredService<IExcludePatternStore>().EnsureSeeded(options.Value.SeedPatterns);
        _seeded = true;
    }

    internal bool IsMatch(Regex regex, string url, ExcludePattern pattern)
    {
        try
        {
            return regex.IsMatch(url);
        }
        catch (RegexMatchTimeoutException)
        {
            logger.LogWarning("Link status: exclude pattern \"{Name}\" timed out on {Url}; treated as no match.", pattern.Name, url);
            return false;
        }
    }

    private Snapshot Current()
    {
        if (!options.Value.Features.ExcludePatterns)
        {
            return Snapshot.Empty;
        }

        var now = timeProvider.GetUtcNow();
        var snapshot = _snapshot;
        if (snapshot is not null && now - snapshot.LoadedAt < TimeToLive)
        {
            return snapshot;
        }

        snapshot = new Snapshot(Load(), now);
        _snapshot = snapshot;
        return snapshot;
    }

    private List<(ExcludePattern Pattern, Regex Regex)> Load()
    {
        var timeout = options.Value.RegexTimeout;
        var compiled = new List<(ExcludePattern, Regex)>();

        try
        {
            // Seeding here too, so seed patterns apply even if nobody opens the tool.
            EnsureSeeded();

            using var scope = scopeFactory.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IExcludePatternStore>();
            foreach (var pattern in store.GetAll().Where(p => p.Enabled))
            {
                try
                {
                    compiled.Add((pattern, PatternRegex.Compile(pattern.Pattern, timeout)));
                }
                catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
                {
                    logger.LogWarning(ex, "Link status: stored pattern \"{Name}\" is not a valid regex and is ignored.", pattern.Name);
                }
            }
        }
        catch (Exception ex)
        {
            // Never break Optimizely's job or reports because the store is unavailable.
            logger.LogError(ex, "Link status: could not load exclude patterns; no links are excluded until they load.");
        }

        return compiled;
    }

    private sealed record Snapshot(List<(ExcludePattern Pattern, Regex Regex)> Patterns, DateTimeOffset LoadedAt)
    {
        public static readonly Snapshot Empty = new([], DateTimeOffset.MinValue);
    }
}
