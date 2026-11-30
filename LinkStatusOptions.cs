using System.ComponentModel.DataAnnotations;
using Nergard.Opti.LinkStatus.Columns;
using Nergard.Opti.LinkStatus.Patterns;

namespace Nergard.Opti.LinkStatus;

/// <summary>
/// Options for Link status (spec §8.2). Bound from the <c>Nergard:LinkStatus</c> configuration
/// section; values set in <c>AddLinkStatus(o => …)</c> are applied after config.
/// </summary>
public sealed class LinkStatusOptions
{
    public const string SectionName = "Nergard:LinkStatus";

    internal static readonly string[] DefaultAllowedRoles = ["WebEditors", "WebAdmins", "Administrators"];
    internal static readonly string[] DefaultPatternEditorRoles = ["WebAdmins", "Administrators"];
    internal static readonly int[] DefaultPageSizes = [25, 50, 100, 200];

    // Array defaults are applied after binding (AddLinkStatus → PostConfigure) when nothing was set,
    // because ConfigurationBinder appends config items to an initialised array instead of replacing it.

    /// <summary>Roles that can open the tool (spec §11.11). Default: WebEditors, WebAdmins, Administrators.</summary>
    public string[] AllowedRoles { get; set; } = [];

    /// <summary>Roles that can create, edit and delete exclude patterns (spec §11.25). Default: WebAdmins, Administrators.</summary>
    public string[] PatternEditorRoles { get; set; } = [];

    /// <summary>Patterns inserted once into an empty store (spec §11.20).</summary>
    public List<SeedPattern> SeedPatterns { get; set; } = [];

    /// <summary>Dark (default) or light (spec §11.31).</summary>
    public LinkStatusTheme Theme { get; set; } = LinkStatusTheme.Dark;

    /// <summary>Allowed "Rows per page" values (spec §11.23). Default: 25, 50, 100, 200.</summary>
    public int[] PageSizes { get; set; } = [];

    /// <summary>Default rows per page; must be one of <see cref="PageSizes"/>.</summary>
    public int DefaultPageSize { get; set; } = 50;

    /// <summary>Safety cap: above this many broken links the report shows a message instead (spec §11.40).</summary>
    [Range(1, int.MaxValue, ErrorMessage = "Nergard:LinkStatus:MaxBrokenLinks must be at least 1.")]
    public int MaxBrokenLinks { get; set; } = 10_000;

    /// <summary>Whether "Published pages only" is ticked on first visit (spec §11.17).</summary>
    public bool PublishedOnlyByDefault { get; set; } = true;

    /// <summary>CSV delimiter. "," by default; ";" suits Excel in many European locales.</summary>
    public char CsvDelimiter { get; set; } = ',';

    /// <summary>Match timeout for exclude patterns (spec §11.18).</summary>
    public TimeSpan RegexTimeout { get; set; } = TimeSpan.FromMilliseconds(250);

    /// <summary>Feature toggles (spec §8.2).</summary>
    public LinkStatusFeatures Features { get; set; } = new();

    /// <summary>The left-rail entry (spec §6.1).</summary>
    public LinkStatusMenuOptions Menu { get; set; } = new();

    /// <summary>Custom report columns (spec §6.2.2). Code only; not bound from config.</summary>
    public LinkStatusColumnCollection Columns { get; } = new();
}

public enum LinkStatusTheme
{
    Dark,
    Light,
}

public sealed class LinkStatusFeatures
{
    /// <summary>
    /// Runtime exclude patterns (spec §6.3). Off: no Patterns tab or "Exclude…" action, and the decorator
    /// passes every call straight through to Optimizely.
    /// </summary>
    public bool ExcludePatterns { get; set; } = true;

    /// <summary>"Acknowledge" on report rows and the "Show acknowledged" filter (spec §6.4).</summary>
    public bool Acknowledge { get; set; } = true;

    /// <summary>The "Export CSV" button and route (spec §11.27).</summary>
    public bool ExportCsv { get; set; } = true;

    /// <summary>The "Export Excel" button and route (spec §11.27).</summary>
    public bool ExportExcel { get; set; } = true;

    /// <summary>Resolve link text from the owner property (spec §6.2.1).</summary>
    public bool LinkText { get; set; } = true;
}

public sealed class LinkStatusMenuOptions
{
    public string Text { get; set; } = "Link status";

    /// <summary>A Font Awesome "thin" icon name as used by Optimizely's own menu items (spec §11.29).</summary>
    public string? IconName { get; set; } = "link-slash-thin";

    public int SortIndex { get; set; } = 1000;
}
