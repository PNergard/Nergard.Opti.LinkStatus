using Nergard.Opti.LinkStatus.Models;

namespace Nergard.Opti.LinkStatus.Services;

/// <summary>The CMS seam for the report (spec §7.3). All Optimizely calls for the views go through here.</summary>
public interface ILinkStatusService
{
    /// <summary>Filters, sorts and pages all broken links (spec §11.40).</summary>
    BrokenLinkReport GetReport(BrokenLinkQuery query);
}
