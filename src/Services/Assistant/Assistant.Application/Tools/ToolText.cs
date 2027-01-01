using System.Globalization;

namespace Assistant.Application.Tools;

/// <summary>Short labels shown under a reference, in the language of the interface.</summary>
public static class ToolText
{
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public static CultureInfo CultureFor(string? acceptLanguage) =>
        acceptLanguage?.TrimStart().StartsWith("en", StringComparison.OrdinalIgnoreCase) == true ? English : Vietnamese;

    public static string Views(long count, string period, CultureInfo culture)
    {
        var number = count.ToString("N0", culture);
        if (IsEnglish(culture))
        {
            var views = count == 1 ? "1 view" : $"{number} views";
            return period switch
            {
                "24h" => $"{views} in 24 hours",
                "7d" => $"{views} in 7 days",
                "30d" => $"{views} in 30 days",
                _ => views
            };
        }
        return period switch
        {
            "24h" => $"{number} lượt xem trong 24 giờ",
            "7d" => $"{number} lượt xem trong 7 ngày",
            "30d" => $"{number} lượt xem trong 30 ngày",
            _ => $"{number} lượt xem"
        };
    }

    public static string Published(DateTimeOffset date, CultureInfo culture) => IsEnglish(culture)
        ? $"Published {date.ToString("MMM d, yyyy", culture)}"
        : $"Đăng ngày {date.ToString("dd'/'MM'/'yyyy", culture)}";

    public static string Count(long count, string vietnamese, string english, CultureInfo culture) =>
        $"{count.ToString("N0", culture)} {(IsEnglish(culture) ? english : vietnamese)}";

    public static string Pick(string vietnamese, string english, CultureInfo culture) =>
        IsEnglish(culture) ? english : vietnamese;

    private static bool IsEnglish(CultureInfo culture) => culture.TwoLetterISOLanguageName == "en";

    /// <summary>Says which items the typed names were taken for, so a wrong match can be noticed.</summary>
    public static string? Filters(params (string Kind, string? Name)[] filters)
    {
        var used = filters.Where(filter => !string.IsNullOrEmpty(filter.Name)).Select(filter => $"{filter.Kind} = {filter.Name}").ToList();
        return used.Count > 0 ? $"Counted only for {string.Join(", ", used)}." : null;
    }

    public static string? Notes(params string?[] notes) =>
        string.Join(' ', notes.Where(note => !string.IsNullOrEmpty(note))) is { Length: > 0 } text ? text : null;
}
