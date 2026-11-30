using Nergard.Opti.LinkStatus.Models;
using Nergard.Opti.LinkStatus.Resources;
using Nergard.Opti.LinkStatus.Services;

namespace Nergard.Opti.LinkStatus.Export;

/// <summary>Turns a report (all rows) into the flat export table (spec §11.27): link text included.</summary>
internal static class ExportTableBuilder
{
    public static ExportTable Build(BrokenLinkReport report)
    {
        var headers = new List<string>
        {
            Strings.ExportLinkText,
            Strings.ExportUrl,
            Strings.ExportStatus,
            Strings.ExportStatusText,
            Strings.ColumnPage,
            Strings.ExportLocation,
            Strings.ExportContentId,
            Strings.FilterLanguage,
            Strings.ExportPublished,
            Strings.ColumnBrokenSince,
            Strings.ColumnLastChecked,
        };

        headers.AddRange(report.ColumnHeaders);
        headers.Add(Strings.ExportEditUrl);

        var rows = report.Items.Select(link =>
        {
            var row = new List<object?>
            {
                link.LinkText,
                link.Url,
                link.HttpStatus,
                StatusText.Long(link.HttpStatus),
                link.OwnerName,
                BrokenLinksViewModel.OwnerDetail(link),
                link.OwnerContent.ToString(),
                link.OwnerLanguage,
                link.OwnerPublished ? Strings.Yes : Strings.No,
                link.FirstDateBroken,
                link.LastChecked,
            };

            row.AddRange(link.ColumnValues);
            row.Add(link.EditUrl);
            return (IReadOnlyList<object?>)row;
        }).ToList();

        return new ExportTable(headers, rows);
    }
}
