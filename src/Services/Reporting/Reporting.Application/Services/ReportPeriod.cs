namespace Reporting.Application.Services;

/// <summary>The last days up to now, counted as calendar days in Vietnam, and the equally long period before.</summary>
public sealed class ReportPeriod
{
    public const int OffsetHours = 7;

    private readonly DateTime firstDay;

    public ReportPeriod(int requestedDays)
    {
        Now = DateTime.UtcNow;
        Days = Math.Clamp(requestedDays > 0 ? requestedDays : 30, 7, 90);
        firstDay = Now.AddHours(OffsetHours).Date.AddDays(1 - Days);
    }

    public int Days { get; }
    public DateTime Now { get; }

    /// <summary>The UTC moment at which the first day starts.</summary>
    public DateTime Start => firstDay.AddHours(-OffsetHours);
    public DateTime PreviousStart => Start.AddDays(-Days);

    public IEnumerable<DateTime> Dates => Enumerable.Range(0, Days).Select(day => firstDay.AddDays(day));
}
