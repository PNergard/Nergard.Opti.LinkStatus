using EPiServer.Core;

namespace Nergard.Opti.LinkStatus.Columns;

/// <summary>Function-based custom columns registered through options (spec §6.2.2).</summary>
public sealed class LinkStatusColumnCollection
{
    private readonly List<ILinkStatusColumn> _columns = [];

    internal IReadOnlyList<ILinkStatusColumn> Items => _columns;

    /// <summary>Adds a column computed from the owning content.</summary>
    public LinkStatusColumnCollection Add(string header, Func<IContent, string?> getValue)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(header);
        ArgumentNullException.ThrowIfNull(getValue);
        _columns.Add(new FuncColumn(header, getValue));
        return this;
    }

    /// <summary>Adds a column for owners of type <typeparamref name="T"/>; other rows show an empty cell.</summary>
    public LinkStatusColumnCollection Add<T>(string header, Func<T, string?> getValue)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(getValue);
        return Add(header, content => content is T typed ? getValue(typed) : null);
    }

    private sealed class FuncColumn(string header, Func<IContent, string?> getValue) : ILinkStatusColumn
    {
        public string Header { get; } = header;

        public string? GetValue(IContent owner) => getValue(owner);
    }
}
