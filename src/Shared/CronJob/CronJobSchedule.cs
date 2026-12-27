using Cronos;

namespace CronJob;

public sealed record CronJobSchedule(
    string CronExpression,
    string TimeZoneId,
    bool Enabled = true)
{
    public DateTimeOffset GetNextRunUtc(DateTimeOffset utcNow)
    {
        var expression = ParseExpression();
        var timeZone = ResolveTimeZone();
        return GetNextRunUtc(expression, utcNow, timeZone);
    }

    public static bool IsValidExpression(string? cronExpression)
    {
        return !string.IsNullOrWhiteSpace(cronExpression) &&
            Cronos.CronExpression.TryParse(cronExpression, out _);
    }

    public static bool IsValidTimeZone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId)) return false;

        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }

    internal CronExpression ParseExpression()
    {
        if (string.IsNullOrWhiteSpace(CronExpression))
        {
            throw new ArgumentException("Cron expression is required.", nameof(CronExpression));
        }

        return Cronos.CronExpression.Parse(CronExpression);
    }

    internal TimeZoneInfo ResolveTimeZone()
    {
        if (string.IsNullOrWhiteSpace(TimeZoneId))
        {
            throw new ArgumentException("Time zone ID is required.", nameof(TimeZoneId));
        }

        return TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);
    }

    internal static DateTimeOffset GetNextRunUtc(
        CronExpression expression,
        DateTimeOffset utcNow,
        TimeZoneInfo timeZone)
    {
        return expression.GetNextOccurrence(utcNow.ToUniversalTime(), timeZone)
            ?? throw new InvalidOperationException("Cron schedule has no next occurrence.");
    }
}
