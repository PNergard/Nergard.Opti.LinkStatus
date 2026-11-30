using EPiServer;
using EPiServer.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Nergard.Opti.LinkStatus.Patterns;

/// <summary>One matched link in the preview.</summary>
public sealed record PreviewMatch(string Url, string PageName);

/// <summary>Result of running a pattern against the soft link index (spec §7.1).</summary>
public sealed record PatternPreview(bool Valid, string? Error, int MatchCount, int PageCount, IReadOnlyList<PreviewMatch> Sample)
{
    public static PatternPreview Invalid(string error) => new(false, error, 0, 0, []);
}

/// <summary>A pattern with its number of matching links, for the list.</summary>
public sealed record PatternWithCount(ExcludePattern Pattern, int LinkCount);

/// <summary>
/// Runs patterns against every indexed external link (spec §11.19), not against a single test URL.
/// "Links" are owner–URL pairs, so a URL used on three pages counts three times.
/// </summary>
public sealed class PatternPreviewService(
    SoftLinkSnapshot snapshot,
    IContentLoader contentLoader,
    IOptions<LinkStatusOptions> options,
    ExcludePatternMatcher matcher,
    ILogger<PatternPreviewService> logger)
{
    public const int SampleSize = 50;

    public PatternPreview Preview(string? pattern)
    {
        var timeout = options.Value.RegexTimeout;
        if (PatternRegex.Validate(pattern, timeout) is { } error)
        {
            return PatternPreview.Invalid(error);
        }

        var regex = PatternRegex.Compile(pattern!, timeout);
        var probe = new ExcludePattern(Guid.Empty, string.Empty, pattern!, null, true);
        var matches = snapshot.Get().Where(u => matcher.IsMatch(regex, u.Url, probe)).ToList();

        var pairs = matches.SelectMany(u => u.OwnerIds.Select(id => (u.Url, Id: id))).ToList();
        var sample = pairs.Take(SampleSize).ToList();
        var names = Names(sample.Select(p => p.Id).Distinct());

        return new PatternPreview(
            Valid: true,
            Error: null,
            MatchCount: pairs.Count,
            PageCount: pairs.Select(p => p.Id).Distinct().Count(),
            Sample: sample.Select(p => new PreviewMatch(p.Url, names.GetValueOrDefault(p.Id, string.Empty))).ToList());
    }

    /// <summary>Link counts per pattern, and the total excluded by any enabled pattern.</summary>
    public (IReadOnlyList<PatternWithCount> Patterns, int ExcludedTotal) Counts(IReadOnlyList<ExcludePattern> patterns)
    {
        var timeout = options.Value.RegexTimeout;
        var urls = snapshot.Get();
        var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<PatternWithCount>(patterns.Count);

        foreach (var pattern in patterns)
        {
            var count = 0;
            try
            {
                var regex = PatternRegex.Compile(pattern.Pattern, timeout);
                foreach (var url in urls)
                {
                    if (matcher.IsMatch(regex, url.Url, pattern))
                    {
                        count += url.OwnerIds.Count;
                        if (pattern.Enabled)
                        {
                            excluded.Add(url.Url);
                        }
                    }
                }
            }
            catch (ArgumentException)
            {
                // Invalid stored pattern: counted as 0; the matcher already logs it.
            }

            result.Add(new PatternWithCount(pattern, count));
        }

        var total = urls.Where(u => excluded.Contains(u.Url)).Sum(u => u.OwnerIds.Count);
        return (result, total);
    }

    private Dictionary<int, string> Names(IEnumerable<int> ids)
    {
        try
        {
            return contentLoader
                .GetItems(ids.Select(id => new ContentReference(id)), new LoaderOptions { LanguageLoaderOption.FallbackWithMaster() })
                .GroupBy(c => c.ContentLink.ID)
                .ToDictionary(g => g.Key, g => g.First().Name);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Link status: could not load page names for the preview.");
            return [];
        }
    }
}
