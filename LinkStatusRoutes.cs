namespace Nergard.Opti.LinkStatus;

/// <summary>Routes and names owned by the package (spec §8.1).</summary>
internal static class LinkStatusRoutes
{
    /// <summary>Base URL of the tool.</summary>
    public const string Base = "nergard/linkstatus";

    /// <summary>Menu path: a top-level entry in Optimizely's left rail, like <c>/global/cms/report</c>.</summary>
    public const string MenuPath = "/global/cms/linkstatus";

    /// <summary>Authorization policy built from <see cref="LinkStatusOptions.AllowedRoles"/>.</summary>
    public const string AccessPolicy = "Nergard.LinkStatus.Access";

    /// <summary>Authorization policy built from <see cref="LinkStatusOptions.PatternEditorRoles"/>.</summary>
    public const string PatternEditorPolicy = "Nergard.LinkStatus.PatternEditor";

    public const string Patterns = Base + "/patterns";

    /// <summary>Embedded view location, kept unique so it can never collide with host views.</summary>
    public const string ViewRoot = "~/Views/NergardLinkStatus";
}
