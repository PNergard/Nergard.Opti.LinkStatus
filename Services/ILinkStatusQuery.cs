using EPiServer;
using EPiServer.Core;
using EPiServer.DataAbstraction;
using Microsoft.Extensions.Options;
using Nergard.Opti.LinkStatus.Models;

namespace Nergard.Opti.LinkStatus.Services;

/// <summary>
/// Read API for host code (spec §6.5): reminder mails, gadgets, owner reports. Applies the same rules as
/// the report: exclusions, acknowledgements, host filters and "published only" (from options).
/// Scoped: resolve it inside a scope in background jobs. Edit URLs from <see cref="GetForContentAsync"/> are absolute.
/// </summary>
public interface ILinkStatusQuery
{
    /// <summary>
    /// Broken links an editor of <paramref name="content"/> would want to fix: links owned by the content
    /// itself and by the shared blocks it uses directly (one level; blocks inside those blocks are not
    /// followed). Empty when the site is over <c>MaxBrokenLinks</c>.
    /// </summary>
    Task<IReadOnlyList<BrokenLink>> GetForContentAsync(ContentReference content, CancellationToken cancellationToken = default);

    /// <summary>
    /// Any query, exactly as the report runs it. Set <see cref="BrokenLinkQuery.Root"/> for a subtree and
    /// <see cref="BrokenLinkQuery.AbsoluteEditUrls"/> for links in mails.
    /// </summary>
    Task<BrokenLinkReport> GetAsync(BrokenLinkQuery query, CancellationToken cancellationToken = default);
}

internal sealed class LinkStatusQuery(
    ILinkStatusService service,
    IContentSoftLinkRepository softLinks,
    IContentLoader contentLoader,
    IOptions<LinkStatusOptions> options) : ILinkStatusQuery
{
    public Task<IReadOnlyList<BrokenLink>> GetForContentAsync(ContentReference content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        cancellationToken.ThrowIfCancellationRequested();

        var owner = content.ToReferenceWithoutVersion();

        // Shared blocks used by the content. Its outgoing soft links with a referenced content link also
        // include links to other pages and media (every permanent link sets ReferencedContentLink,
        // SoftLink.Url, 13.1.0), so only references that load as blocks are kept.
        var referenced = softLinks.Load(owner, false)
            .Select(l => l.ReferencedContentLink)
            .Where(r => !ContentReference.IsNullOrEmpty(r))
            .Select(r => r.ToReferenceWithoutVersion())
            .Distinct()
            .ToList();

        var owners = contentLoader.GetItems(referenced, new LoaderOptions { LanguageLoaderOption.MasterLanguage() })
            .Where(c => c is BlockData)
            .Select(c => c.ContentLink.ToReferenceWithoutVersion())
            .Append(owner)
            .ToHashSet();

        var report = service.GetReport(new BrokenLinkQuery
        {
            Owners = owners,
            PublishedOnly = options.Value.PublishedOnlyByDefault,
            Page = 1,
            PageSize = int.MaxValue,
            AbsoluteEditUrls = true,
        });

        return Task.FromResult<IReadOnlyList<BrokenLink>>(report.Items);
    }

    public Task<BrokenLinkReport> GetAsync(BrokenLinkQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(service.GetReport(query));
    }
}
