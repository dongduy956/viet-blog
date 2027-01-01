using Microsoft.Extensions.Options;

namespace Assistant.Application.Chat;

/// <summary>Site-wide cap per UTC day that protects the AI quota. Kept in memory, so a restart resets it.</summary>
public sealed class DailyQuestionCounter(TimeProvider time, IOptions<AssistantOptions> options)
{
    private readonly Lock gate = new();
    private DateOnly day;
    private int count;

    public bool TryTake()
    {
        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        lock (gate)
        {
            if (day != today) (day, count) = (today, 0);
            if (count >= options.Value.DailyQuestionLimit) return false;
            count++;
            return true;
        }
    }
}
