using Assistant.Application;
using Assistant.Grpc.Services;
using Contracts.Common;
using Contracts.Results;
using Observability;

var builder = WebApplication.CreateBuilder(args);
builder.AddAppObservability("app-assistant", enableGrpcHealthChecks: true);
builder.Services.AddApplicationServices(builder.Configuration);
builder.Services.AddGrpc(options => options.Interceptors.Add<JwtValidationInterceptor>());

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapAppObservability(enableGrpcHealthChecks: true);
app.MapGrpcService<AssistantGrpcServiceImpl>();
app.MapMcp("/mcp");
app.MapGet("/health", () => Results.Ok(ServiceResult.Success(new { status = "healthy", service = "assistant" })));
app.Run();

public partial class Program { }
