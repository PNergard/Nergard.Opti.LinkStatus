using System.Text.RegularExpressions;

namespace Nergard.Opti.LinkStatus.Patterns;

/// <summary>
/// .NET regex compiled server-side (spec §11.18). Case-insensitive like Optimizely's own ExcludePatterns,
/// and <see cref="RegexOptions.NonBacktracking"/> so matching is linear in the URL length: one pattern can
/// never stall the job, the reports or the preview. That engine rejects backreferences, lookarounds and
/// atomic groups, which <see cref="Validate"/> reports. The match timeout stays as a second guard.
/// </summary>
public static class PatternRegex
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking;

    /// <summary>Returns null when valid, otherwise a message suitable for the UI.</summary>
    public static string? Validate(string? pattern, TimeSpan timeout)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return Resources.Strings.PatternRequired;
        }

        try
        {
            _ = Compile(pattern, timeout);
            return null;
        }
        catch (RegexParseException ex)
        {
            return string.Format(Resources.Strings.PatternInvalid, ex.Offset, ex.Error switch
            {
                RegexParseError.InsufficientClosingParentheses => Resources.Strings.PatternErrorClosingParen,
                RegexParseError.InsufficientOpeningParentheses => Resources.Strings.PatternErrorOpeningParen,
                RegexParseError.UnterminatedBracket => Resources.Strings.PatternErrorBracket,
                _ => ex.Message,
            });
        }
        catch (NotSupportedException)
        {
            return Resources.Strings.PatternUnsupported;
        }
        catch (ArgumentException ex)
        {
            return ex.Message;
        }
    }

    internal static Regex Compile(string pattern, TimeSpan timeout) => new(pattern, Options, timeout);
}
