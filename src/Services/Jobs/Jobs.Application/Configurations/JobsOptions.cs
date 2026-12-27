namespace Jobs.Application.Configurations;

public sealed class JobsOptions
{
    public const string SectionName = "Jobs";
    public string AuthSourceUrl { get; set; } = "http://localhost:5001";
    public string JobsSourceUrl { get; set; } = "http://localhost:5005";
    public string PostSourceUrl { get; set; } = "http://localhost:5002";
    public string NotificationSourceUrl { get; set; } = "http://localhost:5004";
    public string StoragePath { get; set; } = "App_Data/exports";
    public string ImportStoragePath { get; set; } = "App_Data/imports";
    public long ImportMaxUploadBytes { get; set; } = 2L * 1024 * 1024 * 1024;
    public int ImportBatchRows { get; set; } = 500;
    public int ImportBatchBytes { get; set; } = 1024 * 1024;
    public int ImportTimeoutMinutes { get; set; } = 240;
    public int ExportConcurrency { get; set; } = 5;
    public int BroadcastConcurrency { get; set; } = 5;
    public int ImportConcurrency { get; set; } = 2;
    public string[] ImportAllowedOrigins { get; set; } = ["http://localhost:3000"];
    public int PollIntervalSeconds { get; set; } = 2;
    public int LeaseSeconds { get; set; } = 60;
    public int HeartbeatSeconds { get; set; } = 10;
    public int MaxAttempts { get; set; } = 3;
    public int TimeoutMinutes { get; set; } = 30;
    public int WaitTimeoutMinutes { get; set; } = 35;
    public bool CleanupEnabled { get; set; } = true;
    public int CleanupRetentionHours { get; set; } = 24;
    public int CleanupBatchSize { get; set; } = 500;
    public string CleanupCron { get; set; } = "0 0 * * *";
    public string CleanupTimeZoneId { get; set; } = "Asia/Ho_Chi_Minh";
}
