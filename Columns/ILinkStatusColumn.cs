using EPiServer.Core;

namespace Nergard.Opti.LinkStatus.Columns;

/// <summary>
/// A custom report column (spec §6.2.2). Shown and exported, not sortable or filterable.
/// </summary>
public interface ILinkStatusColumn
{
    /// <summary>Column header text.</summary>
    string Header { get; }

    /// <summary>
    /// The cell value for a link owned by <paramref name="owner"/>: the page, or the block itself for a
    /// link in a shared block. Return null for an empty cell.
    /// </summary>
    string? GetValue(IContent owner);
}
