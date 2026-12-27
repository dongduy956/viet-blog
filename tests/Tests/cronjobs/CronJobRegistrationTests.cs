using CronJob;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Tests;

public sealed class CronJobRegistrationTests
{
    [Fact]
    public void AddJob_registers_scoped_job_and_hosted_service()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddJob<TestCronJob>("0 0 * * *", TimeZoneInfo.Utc.Id);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.IsType<TestCronJob>(scope.ServiceProvider.GetRequiredService<TestCronJob>());
        Assert.Single(provider.GetServices<IHostedService>());
    }

    public sealed class TestCronJob : ICronJob
    {
        public Task ExecuteAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
