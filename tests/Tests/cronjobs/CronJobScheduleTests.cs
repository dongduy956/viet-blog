using CronJob;

namespace Tests;

public sealed class CronJobScheduleTests
{
    [Fact]
    public void Schedules_next_run_at_midnight_in_configured_time_zone()
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");
        var now = new DateTimeOffset(2026, 9, 26, 16, 30, 0, TimeSpan.Zero);
        var schedule = new CronJobSchedule("0 0 * * *", timeZone.Id);

        var nextRun = schedule.GetNextRunUtc(now);

        Assert.Equal(new DateTimeOffset(2026, 9, 26, 17, 0, 0, TimeSpan.Zero), nextRun);
        Assert.Equal(
            new DateTimeOffset(2026, 9, 27, 0, 0, 0, TimeSpan.FromHours(7)),
            TimeZoneInfo.ConvertTime(nextRun, timeZone));
    }
}
