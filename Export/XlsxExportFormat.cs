using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using Nergard.Opti.LinkStatus.Resources;

namespace Nergard.Opti.LinkStatus.Export;

/// <summary>
/// A minimal, dependency-free .xlsx writer (spec §11.33): one sheet, a bold frozen header row,
/// inline strings, numbers and dates. Enough for a flat table; nothing more.
/// </summary>
internal sealed class XlsxExportFormat : IExportFormat
{
    private const string MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string PackageRelNs = "http://schemas.openxmlformats.org/package/2006/relationships";

    // Style indexes in styles.xml: 0 = default, 1 = bold header, 2 = date.
    private const int HeaderStyle = 1;
    private const int DateStyle = 2;

    public string Key => "xlsx";
    public string ButtonText => Strings.ExportExcel;
    public string ContentType => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public string Extension => "xlsx";

    public void Write(ExportTable table, Stream output)
    {
        using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);

        Entry(zip, "[Content_Types].xml", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
              <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
              <Default Extension="xml" ContentType="application/xml"/>
              <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
              <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
              <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
            </Types>
            """);
        Entry(zip, "_rels/.rels", $"""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="{PackageRelNs}">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
            </Relationships>
            """);
        Entry(zip, "xl/workbook.xml", $"""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <workbook xmlns="{MainNs}" xmlns:r="{RelNs}">
              <sheets><sheet name="{Strings.ExportSheetName}" sheetId="1" r:id="rId1"/></sheets>
            </workbook>
            """);
        Entry(zip, "xl/_rels/workbook.xml.rels", $"""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="{PackageRelNs}">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
              <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
            </Relationships>
            """);
        Entry(zip, "xl/styles.xml", $"""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <styleSheet xmlns="{MainNs}">
              <numFmts count="1"><numFmt numFmtId="164" formatCode="yyyy-mm-dd hh:mm"/></numFmts>
              <fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts>
              <fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills>
              <borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders>
              <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
              <cellXfs count="3">
                <xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>
                <xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0" applyFont="1"/>
                <xf numFmtId="164" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
              </cellXfs>
            </styleSheet>
            """);

        var sheet = zip.CreateEntry("xl/worksheets/sheet1.xml", CompressionLevel.Fastest);
        using var stream = sheet.Open();
        using var xml = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false), CheckCharacters = false });

        xml.WriteStartDocument(standalone: true);
        xml.WriteStartElement("worksheet", MainNs);
        xml.WriteStartElement("sheetViews", MainNs);
        xml.WriteStartElement("sheetView", MainNs);
        xml.WriteAttributeString("workbookViewId", "0");
        xml.WriteStartElement("pane", MainNs);
        xml.WriteAttributeString("ySplit", "1");
        xml.WriteAttributeString("topLeftCell", "A2");
        xml.WriteAttributeString("activePane", "bottomLeft");
        xml.WriteAttributeString("state", "frozen");
        xml.WriteEndElement();
        xml.WriteEndElement();
        xml.WriteEndElement();
        xml.WriteStartElement("sheetData", MainNs);

        WriteRow(xml, 1, table.Headers, HeaderStyle);
        for (var i = 0; i < table.Rows.Count; i++)
        {
            WriteRow(xml, i + 2, table.Rows[i], style: null);
        }

        xml.WriteEndElement(); // sheetData
        xml.WriteEndElement(); // worksheet
        xml.WriteEndDocument();
    }

    private static void WriteRow(XmlWriter xml, int rowNumber, IEnumerable<object?> cells, int? style)
    {
        xml.WriteStartElement("row", MainNs);
        xml.WriteAttributeString("r", rowNumber.ToString(CultureInfo.InvariantCulture));

        var column = 0;
        foreach (var cell in cells)
        {
            column++;
            if (cell is null)
            {
                continue;
            }

            xml.WriteStartElement("c", MainNs);
            xml.WriteAttributeString("r", ColumnName(column) + rowNumber.ToString(CultureInfo.InvariantCulture));

            switch (cell)
            {
                case int or long or double or decimal:
                    if (style is { } s) xml.WriteAttributeString("s", s.ToString(CultureInfo.InvariantCulture));
                    xml.WriteElementString("v", MainNs, Convert.ToString(cell, CultureInfo.InvariantCulture));
                    break;

                case DateTime date:
                    xml.WriteAttributeString("s", DateStyle.ToString(CultureInfo.InvariantCulture));
                    xml.WriteElementString("v", MainNs, date.ToOADate().ToString(CultureInfo.InvariantCulture));
                    break;

                default:
                    xml.WriteAttributeString("t", "inlineStr");
                    if (style is { } st) xml.WriteAttributeString("s", st.ToString(CultureInfo.InvariantCulture));
                    xml.WriteStartElement("is", MainNs);
                    xml.WriteStartElement("t", MainNs);
                    xml.WriteAttributeString("xml", "space", null, "preserve");
                    xml.WriteString(Truncate(XmlSafe(cell.ToString() ?? string.Empty)));
                    xml.WriteEndElement();
                    xml.WriteEndElement();
                    break;
            }

            xml.WriteEndElement();
        }

        xml.WriteEndElement();
    }

    /// <summary>Excel rejects cells longer than 32 767 characters.</summary>
    private static string Truncate(string value)
    {
        if (value.Length <= MaxCellLength)
        {
            return value;
        }

        // Never cut a surrogate pair in half: that would be invalid XML.
        var length = char.IsHighSurrogate(value[MaxCellLength - 1]) ? MaxCellLength - 1 : MaxCellLength;
        return value[..length];
    }

    private const int MaxCellLength = 32_767;

    /// <summary>1 → A, 27 → AA.</summary>
    internal static string ColumnName(int index)
    {
        var name = string.Empty;
        while (index > 0)
        {
            var remainder = (index - 1) % 26;
            name = (char)('A' + remainder) + name;
            index = (index - 1) / 26;
        }

        return name;
    }

    /// <summary>Drops characters XML 1.0 can't hold (control characters in pasted URLs).</summary>
    private static string XmlSafe(string value)
    {
        if (value.All(XmlConvert.IsXmlChar))
        {
            return value;
        }

        var builder = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
            {
                builder.Append(c).Append(value[++i]);
            }
            else if (XmlConvert.IsXmlChar(c))
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    private static void Entry(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Fastest);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content.TrimStart());
    }
}
