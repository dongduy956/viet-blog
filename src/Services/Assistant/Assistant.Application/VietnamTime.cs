using System.Globalization;

namespace Assistant.Application;

/// <summary>Dates are shown the way readers in Vietnam see them. The country has one offset and no daylight saving.</summary>
public static class VietnamTime
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(7);

    public static DateTimeOffset From(DateTimeOffset value) => value.ToOffset(Offset);

    public static DateTimeOffset? Parse(string? value) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
            ? From(date)
            : null;
}
