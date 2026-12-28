using System.Globalization;

namespace Quizzer.ConsoleUI.Helpers;

public static class ConsoleFormat
{
    public const string DateTimeFormat = "yyyy-MM-dd HH:mm";
    public const string DateTimeWithSecondsFormat = "yyyy-MM-dd HH:mm:ss";

    public static string FormatLocalDateTime(DateTime utc) =>
        utc.ToLocalTime().ToString(DateTimeFormat, CultureInfo.InvariantCulture);

    public static string FormatLocalDateTimeWithSeconds(DateTime utc) =>
        utc.ToLocalTime().ToString(DateTimeWithSecondsFormat, CultureInfo.InvariantCulture);

    public static string FormatDuration(TimeSpan duration) =>
        duration.TotalHours >= 1
            ? duration.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
            : duration.ToString(@"mm\:ss", CultureInfo.InvariantCulture);

    public static string Truncate(string text, int maxLength) =>
        text.Length <= maxLength ? text : $"{text[..maxLength]}...";

    public static string StripParameterSuffix(string message)
    {
        var suffixIndex = message.IndexOf(" (Parameter '", StringComparison.Ordinal);
        return suffixIndex >= 0 ? message[..suffixIndex] : message;
    }
}