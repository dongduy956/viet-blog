using System.Globalization;
using Google.Protobuf.WellKnownTypes;

namespace Assistant.Application;

/// <summary>Dates are shown the way readers in Vietnam see them. The country has one offset and no daylight saving.</summary>
public static class VietnamTime
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(7);

    public static DateTimeOffset From(DateTimeOffset value) => value.ToOffset(Offset);

    public static DateTimeOffset StartOf(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), Offset);

    public static DateTimeOffset At(DateTime local) => new(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Offset);

    public static DateTimeOffset? Parse(string? value) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
            ? From(date)
            : null;

    /// <summary>The text a tool returns for a date, empty when there is none.</summary>
    public static string Text(string? value) => Text(Parse(value));

    public static string Text(Timestamp? value) => Text(value == null ? null : From(value.ToDateTimeOffset()));

    private static string Text(DateTimeOffset? value) =>
        value?.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture) ?? string.Empty;
}
