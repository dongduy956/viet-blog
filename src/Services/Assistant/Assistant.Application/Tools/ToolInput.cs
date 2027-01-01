using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using ModelContextProtocol;

namespace Assistant.Application.Tools;

/// <summary>Checks what the model sent. Messages say how to correct the call, because the model reads them.</summary>
internal static class ToolInput
{
    public const string FromDescription = "First day, yyyy-MM-dd in Vietnam time. Leave out for no start.";
    public const string ToDescription = "Last day, yyyy-MM-dd in Vietnam time, included. Leave out for up to now.";
    public const string LimitDescription = "Number of items to return, 1 to 20";

    public static string OneOf(string value, string name, params string[] allowed) =>
        allowed.Contains(value) ? value : throw new McpException($"{name} must be one of: {string.Join(", ", allowed)}.");

    public static string Required(string? value, string name, int maxLength) =>
        Optional(value, name, maxLength) ?? throw new McpException($"{name} is missing. Ask the person for it.");

    /// <summary>Trimmed, or null when there is nothing in it.</summary>
    public static string? Optional(string? value, string name, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var text = value.Trim();
        return text.Length <= maxLength ? text : throw new McpException($"{name} can hold at most {maxLength} characters.");
    }

    public static int Limit(int value, int max = 20) => Math.Clamp(value, 1, max);

    public static Timestamp? From(string? day) => Day(day, "from") is { } start ? start.ToTimestamp() : null;

    // The last microsecond of the day, because some services include the end and others do not.
    public static Timestamp? To(string? day) => Day(day, "to") is { } start ? start.AddDays(1).AddMicroseconds(-1).ToTimestamp() : null;

    private static DateTimeOffset? Day(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? VietnamTime.StartOf(day)
            : throw new McpException($"{name} must be a date such as 2026-12-31.");
    }
}
