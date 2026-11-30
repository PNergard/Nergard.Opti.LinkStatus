using EPiServer.Core;
using EPiServer.DataAbstraction;

namespace Nergard.Opti.LinkStatus.Filters;

/// <summary>
/// A host rule that hides broken links from the report, exports and <c>ILinkStatusQuery</c>
/// (spec §8.5), for example everything under a subtree. Applied before the user's filters, so counts
/// and filter options agree. Register with
/// <c>services.TryAddEnumerable(ServiceDescriptor.Scoped&lt;IBrokenLinkFilter, MyFilter&gt;())</c>
/// (scoped or singleton both work).
/// </summary>
public interface IBrokenLinkFilter
{
    /// <summary>
    /// Return false to hide the link. <paramref name="link"/> is shared with other requests and with
    /// Optimizely's own report through a short-lived (5 s) cache: read it, never change it.
    /// </summary>
    bool Include(SoftLink link, IContent owner);
}
