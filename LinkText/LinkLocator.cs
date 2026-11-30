using EPiServer.Core;
using EPiServer.DataAbstraction;
using Microsoft.Extensions.Logging;

namespace Nergard.Opti.LinkStatus.LinkText;

/// <summary>Where a link sits and what its text is (spec §6.2.1).</summary>
internal sealed record LinkLocation(string? Location, string? Text, int Occurrences);

/// <summary>
/// Finds the property a soft link points at and resolves its text. For links in property blocks and
/// content-area inline blocks the owner is the page while <c>OwnerPropertyDefinition</c> is the block's
/// inner property (DefaultContentSoftLinkIndexer, EPiServer 13.1.0), so the walk recurses into them.
/// Several blocks of the same type share inner definition ids, so every candidate is tried and the first
/// one that contains the URL wins.
/// Singleton: <see cref="ILinkTextResolver"/> implementations must be registered as singletons too.
/// </summary>
internal sealed class LinkLocator(
    IEnumerable<ILinkTextResolver> resolvers,
    IPropertyDefinitionRepository propertyDefinitions,
    ILogger<LinkLocator> logger)
{
    private const int MaxDepth = 6;

    public LinkLocation Locate(IContentData owner, SoftLink link, bool resolveText)
    {
        var definition = link.OwnerPropertyDefinition;
        if (definition is null)
        {
            return new LinkLocation(null, null, 1);
        }

        try
        {
            var candidates = new List<Candidate>();
            Collect(owner, definition.ID, [], candidates, 0);
            var fallbackLocation = Location(candidates.FirstOrDefault()?.Path ?? [], definition);

            if (!resolveText)
            {
                return new LinkLocation(fallbackLocation, null, 1);
            }

            foreach (var candidate in candidates)
            {
                if (candidate.Property.Value is not { } value)
                {
                    continue;
                }

                foreach (var resolver in resolvers)
                {
                    if (resolver.Resolve(value, link.Url) is { } match)
                    {
                        return new LinkLocation(Location(candidate.Path, definition), match.Text, Math.Max(1, match.Occurrences));
                    }
                }
            }

            return new LinkLocation(fallbackLocation, null, 1);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Link status: could not resolve link text for soft link {SoftLinkId}.", link.Id);
            return new LinkLocation(Caption(definition), null, 1);
        }
    }

    private void Collect(IContentData data, int definitionId, List<string> path, List<Candidate> candidates, int depth)
    {
        foreach (var property in data.Property)
        {
            if (property.PropertyDefinitionID == definitionId)
            {
                candidates.Add(new Candidate(property, [.. path]));
            }
        }

        if (depth >= MaxDepth)
        {
            return;
        }

        foreach (var property in data.Property)
        {
            switch (property.Value)
            {
                case BlockData block when !property.IsNull:
                    path.Add(Caption(property));
                    Collect(block, definitionId, path, candidates, depth + 1);
                    path.RemoveAt(path.Count - 1);
                    break;

                case ContentArea area:
                    string? areaCaption = null;
                    foreach (var item in area.Items)
                    {
                        if (item.InlineBlock is not { } inline)
                        {
                            continue;
                        }

                        path.Add(areaCaption ??= Caption(property));
                        Collect(inline, definitionId, path, candidates, depth + 1);
                        path.RemoveAt(path.Count - 1);
                    }

                    break;
            }
        }
    }

    private static string Location(IReadOnlyList<string> path, PropertyDefinition definition) =>
        string.Join(" › ", path.Append(Caption(definition)));

    private string Caption(PropertyData property)
    {
        if (property.PropertyDefinitionID > 0 && propertyDefinitions.Load(property.PropertyDefinitionID) is { } definition)
        {
            return Caption(definition);
        }

        return property.Name;
    }

    private static string Caption(PropertyDefinition definition) =>
        string.IsNullOrWhiteSpace(definition.EditCaption) ? definition.Name : definition.EditCaption;

    private sealed record Candidate(PropertyData Property, IReadOnlyList<string> Path);
}
