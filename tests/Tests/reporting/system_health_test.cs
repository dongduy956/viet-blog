using Contracts.Protos.Reporting;
using Grpc.Health.V1;
using Grpc.HealthCheck;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Application.Services;

namespace Tests;

[Collection("reporting_api")]
public sealed class system_health_test(host_reporting host)
{
    [Fact]
    public async Task shows_which_services_run_refuse_or_do_not_answer()
    {
        await using var stopping = await HealthServerAsync(HealthCheckResponse.Types.ServingStatus.NotServing);
        await using var running = await HealthServerAsync(HealthCheckResponse.Types.ServingStatus.Serving);
        await using var web = host.Host.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            foreach (var service in SystemHealthService.Services)
                services.AddHttpClient(SystemHealthService.ClientName(service)).ConfigurePrimaryHttpMessageHandler(() => service switch
                {
                    "Jobs" => stopping.GetTestServer().CreateHandler(),
                    "Assistant" => new NoAnswer(),
                    _ => running.GetTestServer().CreateHandler()
                });
        }));
        await using var scope = web.Services.CreateAsyncScope();
        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "settings:1");

        var health = (await scope.ServiceProvider.GetRequiredService<SystemHealthService>().GetAsync()).ShouldSucceed();

        Assert.Equal(SystemHealthService.Services, health.Services.Select(service => service.Service));
        Assert.All(health.Services, service => Assert.Equal(
            service.Service switch { "Jobs" => "unhealthy", "Assistant" => "unreachable", _ => "healthy" }, service.Status));
    }

    [Fact]
    public async Task needs_the_right_to_read_settings()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "posts:31", "settings:4");

        var result = await scope.ServiceProvider.GetRequiredService<SystemHealthService>().GetAsync();

        Assert.Equal(403, Assert.Single(result.Errors).StatusCode);
    }

    private static async Task<WebApplication> HealthServerAsync(HealthCheckResponse.Types.ServingStatus status)
    {
        var health = new HealthServiceImpl();
        health.SetStatus(string.Empty, status);
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddGrpc();
        builder.Services.AddSingleton(health);
        var app = builder.Build();
        app.MapGrpcService<HealthServiceImpl>();
        await app.StartAsync();
        return app;
    }

    private sealed class NoAnswer : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("Connection refused.");
    }
}
