using System.Text;
using System.Text.RegularExpressions;
using EPiServer.Core;
using EPiServer.HtmlParsing;
using Nergard.Opti.LinkStatus.Resources;

namespace Nergard.Opti.LinkStatus.LinkText;

/// <summary>
/// Link text for rich text (spec §6.2.1): the inner text of the matching <c>&lt;a&gt;</c>, or
/// "Image: {alt}" for <c>&lt;img src&gt;</c> and <c>background</c> on <c>&lt;table&gt;</c>/<c>&lt;td&gt;</c>
/// (the elements XhtmlStringIndexer indexes).
/// </summary>
internal sealed partial class XhtmlStringLinkTextResolver : ILinkTextResolver
{
    public LinkTextMatch? Resolve(object propertyValue, string url)
    {
        if (propertyValue is not XhtmlString xhtml)
        {
            return null;
        }

        string? firstText = null;
        var found = false;
        var occurrences = 0;

        StringBuilder? anchorText = null; // non-null while inside a matching <a>
        var anchorDepth = 0;

        foreach (var fragment in new HtmlStreamReader(xhtml.ToInternalString()))
        {
            switch (fragment)
            {
                case ElementFragment element when anchorText is null:
                    if (element.NameEquals("a") && LinkUrl.MatchesAnchor(Attribute(element, "href"), url))
                    {
                        occurrences++;
                        if (element.IsEmpty)
                        {
                            Capture(string.Empty);
                        }
                        else
                        {
                            anchorText = new StringBuilder();
                            anchorDepth = 1;
                        }
                    }
                    else if (IsImageMatch(element, url))
                    {
                        occurrences++;
                        var alt = Attribute(element, "alt");
                        Capture(string.IsNullOrWhiteSpace(alt) ? Strings.LinkTextImage : string.Format(Strings.LinkTextImageWithAlt, alt.Trim()));
                    }

                    break;

                case ElementFragment nested when anchorText is not null && nested.NameEquals("a") && !nested.IsEmpty:
                    anchorDepth++;
                    break;

                case ElementFragment image when anchorText is not null && image.NameEquals("img"):
                    var imageAlt = Attribute(image, "alt");
                    if (!string.IsNullOrWhiteSpace(imageAlt))
                    {
                        anchorText.Append(' ').Append(imageAlt);
                    }

                    break;

                case EndElementFragment end when anchorText is not null && end.NameEquals("a"):
                    if (--anchorDepth == 0)
                    {
                        Capture(anchorText.ToString());
                        anchorText = null;
                    }

                    break;

                case TextFragment text when anchorText is not null:
                    anchorText.Append(System.Net.WebUtility.HtmlDecode(text.Value));
                    break;
            }
        }

        if (anchorText is not null)
        {
            Capture(anchorText.ToString()); // unclosed <a>
        }

        return found ? new LinkTextMatch(firstText, occurrences) : null;

        void Capture(string raw)
        {
            if (found)
            {
                return;
            }

            found = true;
            var collapsed = Whitespace().Replace(raw, " ").Trim();
            firstText = collapsed.Length == 0 ? null : collapsed;
        }
    }

    private static bool IsImageMatch(ElementFragment element, string url) =>
        (element.NameEquals("img") && LinkUrl.MatchesRaw(Attribute(element, "src"), url))
        || ((element.NameEquals("table") || element.NameEquals("td")) && LinkUrl.MatchesRaw(Attribute(element, "background"), url));

    private static string? Attribute(ElementFragment element, string name) =>
        element.HasAttributes ? element.Attributes[name]?.UnquotedValue : null;

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
