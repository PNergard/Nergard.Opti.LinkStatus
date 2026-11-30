namespace Nergard.Opti.LinkStatus.LinkText;

/// <summary>
/// Finds the visible text of a link inside a property value (spec §6.2.1). Register more with
/// <c>services.TryAddEnumerable(ServiceDescriptor.Singleton&lt;ILinkTextResolver, MyResolver&gt;())</c>.
/// Resolvers must be singletons (they are used by a singleton) and thread-safe.
/// </summary>
public interface ILinkTextResolver
{
    /// <summary>
    /// Returns a match when this resolver handles <paramref name="propertyValue"/> and finds
    /// <paramref name="url"/> in it; null when it doesn't handle the value or the URL isn't there.
    /// </summary>
    LinkTextMatch? Resolve(object propertyValue, string url);
}

/// <param name="Text">The link text, or null when the link has none.</param>
/// <param name="Occurrences">How many times the URL occurs in the value.</param>
public sealed record LinkTextMatch(string? Text, int Occurrences = 1);
