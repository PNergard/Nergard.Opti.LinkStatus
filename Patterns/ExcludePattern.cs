namespace Nergard.Opti.LinkStatus.Patterns;

/// <summary>An exclude pattern (spec §7.1). No audit fields (spec §11.26).</summary>
public sealed record ExcludePattern(Guid Id, string Name, string Pattern, string? Comment, bool Enabled);

/// <summary>A seed pattern from options (spec §11.20). Bindable from config.</summary>
public sealed class SeedPattern
{
    public SeedPattern()
    {
    }

    public SeedPattern(string name, string pattern, string? comment = null)
    {
        Name = name;
        Pattern = pattern;
        Comment = comment;
    }

    public string Name { get; set; } = string.Empty;
    public string Pattern { get; set; } = string.Empty;
    public string? Comment { get; set; }
}
