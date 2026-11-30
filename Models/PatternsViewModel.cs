using System.Globalization;
using Nergard.Opti.LinkStatus.Patterns;
using Nergard.Opti.LinkStatus.Resources;

namespace Nergard.Opti.LinkStatus.Models;

/// <summary>The pattern editor form (spec §6.3).</summary>
public sealed class PatternForm
{
    public Guid? Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Pattern { get; set; } = string.Empty;
    public string? Comment { get; set; }
    public bool Enabled { get; set; } = true;

    public bool IsNew => Id is null;

    public static PatternForm From(ExcludePattern pattern) => new()
    {
        Id = pattern.Id, Name = pattern.Name, Pattern = pattern.Pattern, Comment = pattern.Comment, Enabled = pattern.Enabled,
    };
}

/// <summary>View model for the Exclude patterns view (mockups 02, 03, 04).</summary>
public sealed class PatternsViewModel
{
    public required IReadOnlyList<PatternWithCount> Patterns { get; init; }
    public required int ExcludedTotal { get; init; }
    public required bool CanEdit { get; init; }
    public required string BaseUrl { get; init; }

    /// <summary>The pattern in the editor; null shows the list only.</summary>
    public PatternForm? Form { get; init; }

    public string? NameError { get; init; }
    public string? PatternError { get; init; }
    public string? CommentError { get; init; }

    /// <summary>A form-level message, e.g. the pattern was deleted elsewhere.</summary>
    public string? Notice { get; init; }

    /// <summary>Server-rendered preview for the pattern in the editor.</summary>
    public PatternPreview? Preview { get; init; }

    public string Heading => string.Format(
        CultureInfo.CurrentCulture,
        Patterns.Count == 1 ? Strings.PatternsHeadingOne : Strings.PatternsHeading,
        Patterns.Count,
        ExcludedTotal);

    public string EditUrl(Guid id) => $"{BaseUrl}?id={id}";

    public string NewUrl => $"{BaseUrl}?new=true";

    public bool IsSelected(Guid id) => Form?.Id == id;
}

/// <summary>Model for the preview fragment (also returned alone to the live preview).</summary>
public sealed record PreviewViewModel(PatternPreview? Preview);
