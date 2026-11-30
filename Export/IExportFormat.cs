namespace Nergard.Opti.LinkStatus.Export;

/// <summary>A flat table to export: headers plus rows of cells (string, int or DateTime, or null).</summary>
public sealed record ExportTable(IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<object?>> Rows);

/// <summary>
/// An export format (spec §8.5). CSV and Excel are built in; hosts add formats with
/// <c>services.TryAddEnumerable(ServiceDescriptor.Singleton&lt;IExportFormat, MyFormat&gt;())</c> or replace one
/// by registering the same <see cref="Key"/> before <c>AddLinkStatus()</c>.
/// </summary>
public interface IExportFormat
{
    /// <summary>URL key, e.g. "csv" (lower case letters/digits). The first format with a key wins.</summary>
    string Key { get; }

    /// <summary>Button text, e.g. "Export CSV".</summary>
    string ButtonText { get; }

    string ContentType { get; }

    /// <summary>File extension without the dot.</summary>
    string Extension { get; }

    void Write(ExportTable table, Stream output);
}
