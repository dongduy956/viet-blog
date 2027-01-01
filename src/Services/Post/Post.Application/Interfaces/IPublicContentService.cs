using Contracts.Protos.Post;
using Contracts.Results;

namespace Post.Application.Interfaces;

public interface IPublicContentService
{
    Task<ServiceResult<ContentOverviewSummary>> GetOverviewAsync(
        ContentOverviewQuery request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<MostViewedPosts>> GetMostViewedAsync(
        MostViewedPostsQuery request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<ReadingReport>> GetReadingReportAsync(
        ReadingReportQuery request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<ReaderDashboardSummary>> GetDashboardAsync(
        ReaderDashboardQuery request,
        long userId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PostActionResult>> RecordProgressAsync(
        ReadingProgressUpdate request,
        long userId,
        CancellationToken cancellationToken = default);
}
