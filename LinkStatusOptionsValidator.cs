using Microsoft.Extensions.Options;

namespace Nergard.Opti.LinkStatus;

/// <summary>Validation run at startup (spec §8.2). Nested objects are checked here because
/// ValidateDataAnnotations does not recurse into them.</summary>
internal sealed class LinkStatusOptionsValidator : IValidateOptions<LinkStatusOptions>
{
    public ValidateOptionsResult Validate(string? name, LinkStatusOptions options)
    {
        var failures = new List<string>();

        if (options.AllowedRoles.Length == 0 || options.AllowedRoles.Any(string.IsNullOrWhiteSpace))
        {
            failures.Add("Nergard:LinkStatus:AllowedRoles must contain at least one role and no empty names.");
        }

        if (options.PageSizes.Length == 0 || options.PageSizes.Any(size => size < 1))
        {
            failures.Add("Nergard:LinkStatus:PageSizes must contain at least one value, all 1 or more.");
        }
        else if (options.PageSizes.Distinct().Count() != options.PageSizes.Length)
        {
            failures.Add("Nergard:LinkStatus:PageSizes must not contain duplicates.");
        }

        if (!options.PageSizes.Contains(options.DefaultPageSize))
        {
            failures.Add($"Nergard:LinkStatus:DefaultPageSize ({options.DefaultPageSize}) must be one of PageSizes ({string.Join(", ", options.PageSizes)}).");
        }

        if (string.IsNullOrWhiteSpace(options.Menu?.Text))
        {
            failures.Add("Nergard:LinkStatus:Menu:Text must not be empty.");
        }

        if (options.PatternEditorRoles.Length == 0 || options.PatternEditorRoles.Any(string.IsNullOrWhiteSpace))
        {
            failures.Add("Nergard:LinkStatus:PatternEditorRoles must contain at least one role and no empty names.");
        }

        if (options.RegexTimeout <= TimeSpan.Zero || options.RegexTimeout > TimeSpan.FromSeconds(10))
        {
            failures.Add("Nergard:LinkStatus:RegexTimeout must be greater than 0 and at most 10 seconds.");
        }

        if (options.CsvDelimiter is '"' or '\'' or '\r' or '\n' or '\0' || char.IsLetterOrDigit(options.CsvDelimiter))
        {
            failures.Add("Nergard:LinkStatus:CsvDelimiter must be a separator such as ',', ';' or a tab, not a quote, letter, digit or line break.");
        }

        for (var i = 0; i < options.SeedPatterns.Count; i++)
        {
            var seed = options.SeedPatterns[i];
            if (string.IsNullOrWhiteSpace(seed.Name))
            {
                failures.Add($"Nergard:LinkStatus:SeedPatterns[{i}] needs a Name.");
            }

            var regexTimeout = options.RegexTimeout > TimeSpan.Zero ? options.RegexTimeout : TimeSpan.FromSeconds(1);
            if (Patterns.PatternRegex.Validate(seed.Pattern, regexTimeout) is { } error)
            {
                failures.Add($"Nergard:LinkStatus:SeedPatterns[{i}] (\"{seed.Name}\"): {error}");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
