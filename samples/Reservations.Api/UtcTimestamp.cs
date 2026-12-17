using System.Globalization;

namespace Reservations.Api;

/// <summary>The single text form of a time, both on the wire and in the database.</summary>
public static class UtcTimestamp
{
    private const string Format = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    public static string ToText(DateTime value) => value.ToString(Format, CultureInfo.InvariantCulture);

    public static DateTime Parse(string text) =>
        TryParse(text, out var value) ? value : throw new FormatException($"'{text}' is not a UTC timestamp.");

    public static bool TryParse(string? text, out DateTime value) => DateTime.TryParseExact(
        text,
        Format,
        CultureInfo.InvariantCulture,
        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
        out value);
}
