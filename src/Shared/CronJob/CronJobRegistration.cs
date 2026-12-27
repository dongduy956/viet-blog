namespace CronJob;

internal sealed class CronJobRegistration<TJob>(
    Func<IServiceProvider, CronJobSchedule> scheduleFactory)
    where TJob : class, ICronJob
{
    public CronJobSchedule CreateSchedule(IServiceProvider serviceProvider)
    {
        return scheduleFactory(serviceProvider)
            ?? throw new InvalidOperationException(
                $"The schedule factory for {typeof(TJob).Name} returned null.");
    }
}
