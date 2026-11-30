using System.Globalization;
using System.Text;
using Microsoft.Extensions.Options;
using Nergard.Opti.LinkStatus.Resources;

namespace Nergard.Opti.LinkStatus.Export;

/// <summary>
/// RFC 4180 CSV, UTF-8 with a BOM so Excel keeps å/ä/ö (spec §10). The delimiter is configurable
/// (<see cref="LinkStatusOptions.CsvDelimiter"/>), because Excel in many European locales expects ";".
/// Cells starting with = + - @ (or tab/CR) are prefixed with an apostrophe to prevent formula injection.
/// </summary>
internal sealed class CsvExportFormat(IOptions<LinkStatusOptions> options) : IExportFormat
{
    public string Key => "csv";
    public string ButtonText => Strings.ExportCsv;
    public string ContentType => "text/csv; charset=utf-8";
    public string Extension => "csv";

    public void Write(ExportTable table, Stream output)
    {
        var delimiter = options.Value.CsvDelimiter;
        using var writer = new StreamWriter(output, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), leaveOpen: true);

        WriteRow(writer, table.Headers, delimiter);
        foreach (var row in table.Rows)
        {
            WriteRow(writer, row, delimiter);
        }
    }

    private static void WriteRow(TextWriter writer, IEnumerable<object?> cells, char delimiter)
    {
        var first = true;
        foreach (var cell in cells)
        {
            if (!first)
            {
                writer.Write(delimiter);
            }

            first = false;
            writer.Write(Escape(Format(cell), delimiter));
        }

        writer.Write("\r\n");
    }

    private static string Format(object? cell) => cell switch
    {
        null => string.Empty,
        DateTime date => date.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => cell.ToString() ?? string.Empty,
    };

    private static string Escape(string value, char delimiter)
    {
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            value = "'" + value;
        }

        return value.IndexOfAny([delimiter, '"', '\r', '\n']) >= 0
            ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : value;
    }
}
