using System.Globalization;
using Microsoft.AspNetCore.WebUtilities;
using Nergard.Opti.LinkStatus.Resources;

namespace Nergard.Opti.LinkStatus.Services;

/// <summary>
/// Status code labels. Optimizely stores a request timeout as 408 (LinkValidator catches
/// TaskCanceledException, 13.1.0); that is the "No response" case in the mockup. Connection failures
/// without a status are stored as null and never count as broken.
/// </summary>
public static class StatusText
{
    /// <summary>Table cell: the code, or "No response" for 408.</summary>
    public static string Short(int status) =>
        status == 408 ? Strings.StatusNoResponse : status.ToString(CultureInfo.InvariantCulture);

    /// <summary>Filter option and cell tooltip: "404 Not Found".</summary>
    public static string Long(int status)
    {
        if (status == 408)
        {
            return Strings.StatusNoResponse;
        }

        var phrase = ReasonPhrases.GetReasonPhrase(status);
        return string.IsNullOrEmpty(phrase)
            ? status.ToString(CultureInfo.InvariantCulture)
            : string.Format(CultureInfo.InvariantCulture, Strings.StatusWithPhrase, status, phrase);
    }
}

/// <summary>Date display for the report (spec §6.2).</summary>
public static class Dates
{
    private static readonly CultureInfo Display = CultureInfo.GetCultureInfo("en-GB");

    public static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Local).ToUniversalTime(),
    };

    /// <summary>"12 Mar 2026".</summary>
    public static string Short(DateTime? value) =>
        value is { } v ? v.ToString("d MMM yyyy", Display) : string.Empty;

    /// <summary>ISO-like full value for <c>title</c> attributes.</summary>
    public static string Full(DateTime? value) =>
        value is { } v ? v.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : string.Empty;

    /// <summary>"just now", "5 min ago", "2 h ago", "3 days ago", then a date.</summary>
    public static string Relative(DateTime? value, DateTime utcNow)
    {
        if (value is null)
        {
            return Strings.NeverChecked;
        }

        var age = utcNow - ToUtc(value.Value);
        return age.TotalMinutes switch
        {
            < 1 => Strings.JustNow,
            < 60 => string.Format(Display, Strings.MinutesAgo, (int)age.TotalMinutes),
            < 60 * 24 => string.Format(Display, Strings.HoursAgo, (int)age.TotalHours),
            < 60 * 24 * 30 => string.Format(Display, (int)age.TotalDays == 1 ? Strings.DayAgo : Strings.DaysAgo, (int)age.TotalDays),
            _ => Short(value),
        };
    }
}
