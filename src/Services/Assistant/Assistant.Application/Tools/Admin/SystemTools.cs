using System.ComponentModel;
using System.Diagnostics;
using Contracts.Protos.Auth;
using Contracts.Protos.Jobs;
using Grpc.Core;
using Grpc.Health.V1;
using Grpc.Net.ClientFactory;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Admin;

public sealed record JobItem(
    string Kind, string Data, string Format, string Status, long Rows, string FileName, string Error, string CreatedAt, string CompletedAt);

public sealed record SettingItem(string Key, string Value, string Description, bool Public, string UpdatedAt);

public sealed record ServiceHealth(string Service, string Status, long Milliseconds);

[McpServerToolType]
public sealed class SystemTools(
    JobGrpcService.JobGrpcServiceClient jobs,
    AuthGrpcService.AuthGrpcServiceClient auth,
    GrpcClientFactory clients,
    ToolContext context)
{
    public static readonly string[] CheckedServices = ["Auth", "Post", "Media", "Notification", "Jobs", "Reporting"];
    private static readonly string[] SecretWords = ["secret", "password", "token", "apikey", "api_key", "private", "credential"];

    internal static bool IsSecret(string settingKey) =>
        SecretWords.Any(word => settingKey.Contains(word, StringComparison.OrdinalIgnoreCase));

    public static string HealthClientName(string service) => $"health-{service}";

    [McpServerTool(Name = "admin_jobs", ReadOnly = true, UseStructuredContent = true)]
    [RequireStaff]
    [Description("The imports and exports of Excel or CSV files started by the person asking, newest first, with progress and errors. Use for " +
        "\"is my export ready\" (\"file xuất xong chưa\") and \"why did my import fail\" (\"nhập file bị lỗi\").")]
    public async Task<ToolResult<JobItem>> JobsAsync(
        [Description(ToolInput.LimitDescription)] int limit = 5,
        CancellationToken cancellationToken = default)
    {
        var catalog = await ToolCall.RunAsync(jobs.ListTransferJobsAsync(
            new TransferJobQuery { Limit = ToolInput.Limit(limit) }, cancellationToken: cancellationToken));
        return new(catalog.Jobs.Select(job => new JobItem(
            job.JobType, job.ResourceType, job.Format, job.Status, job.RowsWritten, PersonalData.Redact(job.FileName),
            PersonalData.Redact(job.Error, 300), VietnamTime.Text(job.CreatedAt), VietnamTime.Text(job.CompletedAt))).ToList(), [])
        {
            Note = "Only jobs of the person asking. Finished jobs and their files are removed after a while."
        };
    }

    [McpServerTool(Name = "admin_settings", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("settings", 1)]
    [Description("All site settings with their values, for example whether registration is open (\"có đang cho đăng ký không\"), whether " +
        "comments are open or need approval, SEO title, contact addresses, social links and reading goal.")]
    public async Task<ToolResult<SettingItem>> SettingsAsync(CancellationToken cancellationToken = default)
    {
        var catalog = await ToolCall.RunAsync(auth.GetSettingsAsync(new SettingParams(), cancellationToken: cancellationToken));
        return new(
            catalog.Settings.Select(setting => new SettingItem(
                setting.Key,
                IsSecret(setting.Key) ? "[hidden]"
                    // Public settings hold addresses that are on the contact page anyway.
                    : setting.IsPublic ? setting.Value : PersonalData.Redact(setting.Value),
                setting.Description, setting.IsPublic, VietnamTime.Text(setting.UpdatedAt))).ToList(),
            [new ToolReference(ToolText.Pick("Cài đặt chung", "General settings", context.Culture), "/admin/settings/general", string.Empty)]);
    }

    [McpServerTool(Name = "admin_system_health", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("settings", 1)]
    [Description("Checks right now whether each backend service is running. Use for \"is the system ok\" (\"hệ thống có ổn không\", " +
        "\"service nào đang lỗi\").")]
    public async Task<ToolResult<ServiceHealth>> HealthAsync(CancellationToken cancellationToken = default)
    {
        var results = await Task.WhenAll(CheckedServices.Select(service => CheckAsync(service, cancellationToken)));
        return new(results, [])
        {
            Note = "The gateway and the assistant work too, otherwise this question could not be answered. The database, search, message queue and " +
                "cache are not checked separately; look at the monitoring dashboards for them."
        };
    }

    private async Task<ServiceHealth> CheckAsync(string service, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        string status;
        try
        {
            var response = await clients.CreateClient<Health.HealthClient>(HealthClientName(service)).CheckAsync(
                new HealthCheckRequest(), deadline: DateTime.UtcNow.AddSeconds(3), cancellationToken: cancellationToken);
            status = response.Status == HealthCheckResponse.Types.ServingStatus.Serving ? "healthy" : "unhealthy";
        }
        catch (RpcException) when (!cancellationToken.IsCancellationRequested)
        {
            status = "unreachable";
        }
        return new(service, status, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }
}
