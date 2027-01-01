namespace Tests;

/// <summary>Calendar days as the dashboards count them, so tests give the same result at any hour.</summary>
internal static class VietnamDay
{
    /// <summary>The UTC moment at which today starts in Vietnam.</summary>
    public static DateTime Today => DateTime.UtcNow.AddHours(7).Date.AddHours(-7);

    public static string Label(DateTime moment) => moment.AddHours(7).ToString("yyyy-MM-dd");
}
