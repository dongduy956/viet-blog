using Contracts.Protos.Auth;
using Contracts.Protos.Jobs;
using Contracts.Protos.Media;
using Contracts.Protos.Notification;
using Contracts.Protos.Post;
using Contracts.Protos.Reporting;
using Contracts.Results;
using Grpc.Core;
using Reporting.Application.Services;

namespace Reporting.Grpc.Services;

public sealed class ReportingGrpcServiceImpl(
    IdentityDashboardService identityDashboard,
    IAdminContentDashboardService contentDashboard,
    MediaDashboardService mediaDashboard,
    AdminNotificationDashboardService notificationDashboard,
    AdminBroadcastDashboardService broadcastDashboard,
    ShortLinkDashboardService shortLinks,
    MetricReportService metricReport,
    SystemHealthService systemHealth)
    : ReportingGrpcService.ReportingGrpcServiceBase
{
    public override async Task<AdminIdentityDashboard> GetAdminIdentityDashboard(
        AdminIdentityDashboardQuery request,
        ServerCallContext context) =>
        (await identityDashboard.GetAsync(request, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task<AdminContentDashboard> GetAdminContentDashboard(
        AdminContentDashboardQuery request,
        ServerCallContext context) =>
        (await contentDashboard.GetAsync(request, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task<AdminMediaDashboard> GetAdminMediaDashboard(
        AdminMediaDashboardQuery request,
        ServerCallContext context) =>
        (await mediaDashboard.GetAsync(request, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task<AdminNotificationDashboard> GetAdminNotificationDashboard(
        AdminNotificationDashboardQuery request,
        ServerCallContext context) =>
        (await notificationDashboard.GetAsync(request, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task<AdminBroadcastDashboard> GetAdminBroadcastDashboard(
        AdminBroadcastDashboardQuery request,
        ServerCallContext context) =>
        (await broadcastDashboard.GetAsync(request, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task<AdminShortLinkDashboard> GetAdminShortLinkDashboard(
        AdminShortLinkDashboardQuery request, ServerCallContext context) =>
        (await shortLinks.GetAsync(request, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task<MetricReport> GetMetricReport(
        MetricReportQuery request,
        ServerCallContext context) =>
        (await metricReport.GetAsync(request, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task<SystemHealth> GetSystemHealth(
        SystemHealthQuery request,
        ServerCallContext context) =>
        (await systemHealth.GetAsync(context.CancellationToken))
        .ToGrpcResponse(response => response);
}
