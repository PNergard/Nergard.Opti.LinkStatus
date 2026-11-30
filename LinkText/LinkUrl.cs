using System.Net;

namespace Nergard.Opti.LinkStatus.LinkText;

/// <summary>
/// URL comparison that matches how Optimizely indexes links (XhtmlStringIndexer and
/// LinkItemToSoftLinkResolver, EPiServer 13.1.0): an <c>&lt;a href&gt;</c> and a link item's Href are
/// stored as <c>WebUtility.UrlDecode(WebUtility.HtmlDecode(href))</c>, while
/// <c>img src</c> and <c>background</c> are stored as the raw attribute value. The stored URL is
/// compared as is, so it is never decoded twice (a literal <c>%25</c> must still match).
/// </summary>
internal static class LinkUrl
{
    public static bool MatchesAnchor(string? href, string storedUrl) =>
        href is not null && Same(WebUtility.UrlDecode(WebUtility.HtmlDecode(href)), storedUrl);

    public static bool MatchesRaw(string? value, string storedUrl) =>
        value is not null && Same(value, storedUrl);

    private static bool Same(string candidate, string storedUrl) =>
        string.Equals(candidate.Trim(), storedUrl.Trim(), StringComparison.OrdinalIgnoreCase);
}
