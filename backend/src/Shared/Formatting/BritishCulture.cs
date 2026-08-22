namespace Shared.Formatting;

using System.Globalization;

public static class BritishCulture
{
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("en-GB");

    public const string ShortDateFormat = "dd/MM/yyyy";

    public const string ShortDateTimeFormat = "dd/MM/yyyy HH:mm";

    /// <summary>Shown instead of a formatted date when the stored value is the sentinel that
    /// ConvertZeroDateTime produces for a legacy MySQL "0000-00-00" datetime.</summary>
    public const string UnknownDateDisplay = "—";

    // Every stored timestamp is UTC (IDateTimeProvider.UtcNow), but the UI must show the
    // observer-facing British local time — otherwise every display is an hour off during BST
    // (late March to late October) and can even show the wrong calendar day just after midnight.
    private static readonly TimeZoneInfo UkTimeZone = ResolveUkTimeZone();

    public static string ToBritishDate(this DateTime value) =>
        IsZeroDateSentinel(value) ? UnknownDateDisplay : ToUkLocal(value).ToString(ShortDateFormat, Culture);

    public static string ToBritishDateTime(this DateTime value) =>
        IsZeroDateSentinel(value) ? UnknownDateDisplay : ToUkLocal(value).ToString(ShortDateTimeFormat, Culture);

    // The connection string forces ConvertZeroDateTime=true (see Infrastructure.DependencyInjection)
    // so a legacy "0000-00-00" MySQL datetime round-trips as DateTime.MinValue instead of
    // throwing. That's not a real sighting/ringing date, so it's shown as unknown rather than
    // the misleading "01/01/0001" the UK timezone conversion would otherwise produce.
    private static bool IsZeroDateSentinel(DateTime value) => value == DateTime.MinValue;

    private static DateTime ToUkLocal(DateTime value)
    {
        // MySQL datetime columns round-trip as Kind.Unspecified — ConvertTimeFromUtc throws
        // unless the value is explicitly marked as UTC first.
        var utc = value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, UkTimeZone);
    }

    // The inverse of ToUkLocal, for filters expressed as a UK-local date (e.g. an admin's "since"
    // export cutoff) that need comparing against stored UTC timestamps. Using UTC midnight
    // directly for that comparison is off by up to an hour during BST — "since 1 July" would
    // silently exclude visitors recorded between 23:00 and 23:59 UTC on 30 June, which is
    // actually 00:00-00:59 on 1 July in the UK.
    public static DateTime UkMidnightToUtc(DateOnly date) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified), UkTimeZone);

    private static TimeZoneInfo ResolveUkTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(
                OperatingSystem.IsWindows() ? "GMT Standard Time" : "Europe/London");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}
