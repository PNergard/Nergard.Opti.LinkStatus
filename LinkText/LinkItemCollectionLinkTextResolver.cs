using EPiServer.SpecializedProperties;

namespace Nergard.Opti.LinkStatus.LinkText;

/// <summary>Link text for link lists: <see cref="LinkItem.Text"/> of the matching item (spec §6.2.1).</summary>
internal sealed class LinkItemCollectionLinkTextResolver : ILinkTextResolver
{
    public LinkTextMatch? Resolve(object propertyValue, string url)
    {
        if (propertyValue is not LinkItemCollection links)
        {
            return null;
        }

        // LinkItemToSoftLinkResolver stores UrlDecode(HtmlDecode(Href)), like an anchor (13.1.0).
        var matches = links.Where(item => LinkUrl.MatchesAnchor(item.Href, url)).ToList();
        if (matches.Count == 0)
        {
            return null;
        }

        var text = matches[0].Text;
        return new LinkTextMatch(string.IsNullOrWhiteSpace(text) ? null : text.Trim(), matches.Count);
    }
}
