namespace CronJob;

public interface ICronJob
{
    Task ExecuteAsync(CancellationToken cancellationToken);
}
