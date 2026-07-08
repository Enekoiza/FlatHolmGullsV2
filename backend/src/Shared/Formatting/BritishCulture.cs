namespace Shared.Formatting;

using System.Globalization;

public static class BritishCulture
{
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("en-GB");

    public const string ShortDateFormat = "dd/MM/yyyy";

    public const string ShortDateTimeFormat = "dd/MM/yyyy HH:mm";

    public static string ToBritishDate(this DateTime value) =>
        value.ToString(ShortDateFormat, Culture);

    public static string ToBritishDateTime(this DateTime value) =>
        value.ToString(ShortDateTimeFormat, Culture);
}
