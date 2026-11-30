using EPiServer.Shell.Navigation;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Nergard.Opti.LinkStatus.Menu;

/// <summary>
/// The left-rail entry (spec §6.1). Top level under <c>/global/cms</c>, like Optimizely's Reports
/// (<c>/global/cms/report</c>, <c>IconName = "chart-mixed-thin"</c>, EPiServer.Cms.Shell.UI 13.1.0).
/// The access policy hides the item from users outside AllowedRoles; the controller enforces it too.
/// The shell uses the URL as given, so PathBase is added here for sites under a virtual directory.
/// </summary>
[MenuProvider]
public class LinkStatusMenuProvider(IOptions<LinkStatusOptions> options, IHttpContextAccessor httpContextAccessor) : IMenuProvider
{
    public IEnumerable<MenuItem> GetMenuItems()
    {
        var menu = options.Value.Menu;
        var pathBase = httpContextAccessor.HttpContext?.Request.PathBase.Value ?? string.Empty;

        yield return new LinkStatusMenuItem(menu.Text, LinkStatusRoutes.MenuPath, pathBase + "/" + LinkStatusRoutes.Base)
        {
            SortIndex = menu.SortIndex,
            IconName = menu.IconName,
            AuthorizationPolicy = LinkStatusRoutes.AccessPolicy,
        };
    }

    /// <summary>
    /// The shell's default <see cref="MenuItem.IsSelected"/> needs an exact path match (EPiServer.Shell 13.1.0).
    /// On sub-pages such as <c>/patterns</c> nothing would match. No product would be selected, and the rail
    /// and add-on menu would never finish loading. So this item counts as selected anywhere under the tool's base path.
    /// </summary>
    private sealed class LinkStatusMenuItem(string text, string path, string url) : UrlMenuItem(text, path, url)
    {
        public override bool IsSelected(HttpContext requestContext)
        {
            var requestPath = requestContext.Request.Path.Value?.Trim('/') ?? string.Empty;
            return requestPath.Equals(LinkStatusRoutes.Base, StringComparison.OrdinalIgnoreCase)
                || requestPath.StartsWith(LinkStatusRoutes.Base + "/", StringComparison.OrdinalIgnoreCase);
        }
    }
}
