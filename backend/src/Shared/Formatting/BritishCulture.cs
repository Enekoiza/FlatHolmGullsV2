namespace Shared.Formatting;

using System.Globalization;

public static class BritishCulture
{
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("en-GB");

    public const string ShortDateFormat = "dd/MM/yyyy";

    public const string ShortDateTimeFormat = "dd/MM/yyyy HH:mm";

    // Every stored timestamp is UTC (IDateTimeProvider.UtcNow), but the UI must show the
    // observer-facing British local time — otherwise every display is an hour off during BST
    // (late March to late October) and can even show the wrong calendar day just after midnight.
    private static readonly TimeZoneInfo UkTimeZone = ResolveUkTimeZone();

    public static string ToBritishDate(this DateTime value) =>
        ToUkLocal(value).ToString(ShortDateFormat, Culture);

    public static string ToBritishDateTime(this DateTime value) =>
        ToUkLocal(value).ToString(ShortDateTimeFormat, Culture);

    private static DateTime ToUkLocal(DateTime value)
    {
        // MySQL datetime columns round-trip as Kind.Unspecified — ConvertTimeFromUtc throws
        // unless the value is explicitly marked as UTC first.
        var utc = value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, UkTimeZone);
    }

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
