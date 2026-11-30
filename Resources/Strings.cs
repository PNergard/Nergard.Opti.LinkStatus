namespace Nergard.Opti.LinkStatus.Resources;

/// <summary>All user-facing UI text (spec §2, §11.12). English only for v1.</summary>
public static class Strings
{
    public const string ToolName = "Link status";

    // Tabs
    public const string TabBrokenLinks = "Broken links";
    public const string TabExcludePatterns = "Exclude patterns";
    public const string TabsLabel = "Link status views";

    // Filters
    public const string FiltersLabel = "Filter broken links";
    public const string FilterStatus = "Status";
    public const string FilterStatusAll = "All statuses";
    public const string FilterDomain = "Domain";
    public const string FilterDomainAll = "All domains";
    public const string FilterPage = "Page";
    public const string FilterPagePlaceholder = "Page name";
    public const string FilterBrokenFor = "Broken for";
    public const string FilterBrokenForAny = "Any time";
    public const string FilterBrokenForDays = "More than {0} days";
    public const string FilterLanguage = "Language";
    public const string FilterLanguageAll = "All languages";
    public const string FilterPublishedOnly = "Published pages only";
    public const string FilterApply = "Apply filters";
    public const string HostInternal = "This site";

    // Count & paging
    public const string CountOne = "1 broken link on 1 page";
    public const string CountMany = "{0:N0} broken links on {1:N0} pages";
    public const string CountManyOnePage = "{0:N0} broken links on 1 page";
    public const string CountZero = "0 broken links";
    public const string PagingLabel = "Pagination";
    public const string PagingShowing = "Showing {0:N0}–{1:N0} of {2:N0}";
    public const string RowsPerPage = "Rows per page";
    public const string Previous = "Previous";
    public const string Next = "Next";

    // Table
    public const string TableCaption = "Broken links, sorted by {0}";
    public const string SortBrokenAsc = "broken since, oldest first";
    public const string SortBrokenDesc = "broken since, newest first";
    public const string SortCheckedAsc = "last checked, oldest first";
    public const string SortCheckedDesc = "last checked, newest first";
    public const string SortStatusAsc = "status, lowest first";
    public const string SortStatusDesc = "status, highest first";
    public const string SortPageAsc = "page, A to Z";
    public const string SortPageDesc = "page, Z to A";
    public const string DetailJoin = "{0} · {1}";
    public const string ColumnLink = "Link";
    public const string ColumnStatus = "Status";
    public const string ColumnPage = "Page";
    public const string ColumnBrokenSince = "Broken since";
    public const string ColumnLastChecked = "Last checked";
    public const string ColumnActions = "Actions";
    public const string ColumnFailed = "–";
    public const string Untitled = "(untitled)";
    public const string SharedBlockUsedOn = "Shared block · used on {0} pages";
    public const string SharedBlockUsedOnOne = "Shared block · used on 1 page";
    public const string SharedBlockUnused = "Shared block · not used";
    public const string Occurrences = "{0} ({1} links)";
    public const string OpenInEditMode = "Open {0} in edit mode";

    // Link text
    public const string LinkTextImage = "Image";
    public const string LinkTextImageWithAlt = "Image: {0}";

    // Status
    public const string StatusNoResponse = "No response";
    public const string StatusWithPhrase = "{0} {1}";

    // Dates
    public const string NeverChecked = "Never";
    public const string JustNow = "just now";
    public const string MinutesAgo = "{0} min ago";
    public const string HoursAgo = "{0} h ago";
    public const string DayAgo = "1 day ago";
    public const string DaysAgo = "{0} days ago";

    // States
    public const string EmptyFiltered = "No broken links match the filters";
    public const string EmptyNone = "No broken links";
    public const string EmptyAllAcknowledged = "All broken links are acknowledged";
    public const string EmptyNoneAcknowledged = "No acknowledged links";
    public const string ShowAcknowledged = "Show acknowledged";
    public const string ClearFilters = "Clear filters";
    public const string OverLimitTitle = "This site has {0:N0} broken links, which is above the configured limit ({1:N0})";
    public const string OverLimitHintBefore = "Raise ";
    public const string OverLimitHintOption = "MaxBrokenLinks";
    public const string OverLimitHintAfter = " in the Link status options to show them.";

    // Patterns view
    public const string PatternsHeading = "{0:N0} patterns · {1:N0} links excluded";
    public const string PatternsHeadingOne = "1 pattern · {1:N0} links excluded";
    public const string PatternsReadOnlyNote = "Links matching these patterns are not checked or reported. Only administrators can change them.";
    public const string PatternsNone = "No exclude patterns";
    public const string PatternNew = "New pattern";
    public const string PatternEdit = "Edit pattern";
    public const string PatternDisabled = "Disabled";
    public const string ColumnName = "Name";
    public const string ColumnPattern = "Pattern";
    public const string ColumnLinks = "Links";
    public const string FieldName = "Name";
    public const string FieldPattern = "Pattern (regular expression)";
    public const string FieldComment = "Comment";
    public const string FieldEnabled = "Enabled";
    public const string Save = "Save";
    public const string Cancel = "Cancel";
    public const string Delete = "Delete";
    public const string PreviewWaiting = "No preview until the pattern is valid.";
    public const string PreviewNoMatches = "Matches no links";
    public const string PreviewMatches = "Matches {0:N0} links on {1:N0} pages";
    public const string PreviewMatchesOnePage = "Matches {0:N0} links on 1 page";
    public const string PreviewMore = "and {0:N0} more";
    public const string PatternNameRequired = "Enter a name.";
    public const string PatternNameTooLong = "The name can be at most 200 characters.";
    public const string PatternTooLong = "The pattern can be at most 2000 characters.";
    public const string PatternCommentTooLong = "The comment can be at most 2000 characters.";
    public const string PatternGone = "This pattern was deleted by someone else. Save to create it again.";
    public const string PatternUnsupported = "Backreferences, lookarounds and atomic groups are not supported. Use a simpler pattern.";
    public const string ExcludeAction = "Exclude…";
    public const string ExcludeActionLabel = "Exclude links to {0}";
    public const string OverLimitPatterns = "Go to exclude patterns";
    public const string OverLimitHintPatterns = ", or add exclude patterns to bring the number down.";

    // Pattern validation
    public const string PatternRequired = "Enter a pattern.";
    public const string PatternInvalid = "Invalid pattern at position {0}: {1}";
    public const string PatternErrorClosingParen = "not enough )'s.";
    public const string PatternErrorOpeningParen = "too many )'s.";
    public const string PatternErrorBracket = "unterminated [] set.";

    // Export
    public const string ExportCsv = "Export CSV";
    public const string ExportExcel = "Export Excel";
    public const string ExportSheetName = "Broken links";
    public const string ExportFileName = "broken-links-{0:yyyy-MM-dd}.{1}";
    public const string ExportLinkText = "Link text";
    public const string ExportUrl = "URL";
    public const string ExportStatus = "Status code";
    public const string ExportStatusText = "Status";
    public const string ExportLocation = "Location";
    public const string ExportContentId = "Content ID";
    public const string ExportPublished = "Published";
    public const string ExportEditUrl = "Edit URL";
    public const string Yes = "Yes";
    public const string No = "No";

    // Acknowledge
    public const string Acknowledge = "Acknowledge";
    public const string AcknowledgeLabel = "Acknowledge the broken link to {0}";
    public const string Unacknowledge = "Undo";
    public const string UnacknowledgeLabel = "Undo acknowledgement for {0}";
    public const string AcknowledgedTag = "Acknowledged";
    public const string FilterShowAcknowledged = "Only acknowledged";

    // Page title
    public const string PageTitle = "{0} – {1}";
}
