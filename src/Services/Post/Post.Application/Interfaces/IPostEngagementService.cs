using Contracts.Protos.Post;
using Contracts.Results;

namespace Post.Application.Interfaces;

public interface IPostEngagementService
{
    Task<ServiceResult<PostActionResult>> SaveAsync(
        PostTarget request,
        long userId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PostActionResult>> UnsaveAsync(
        PostTarget request,
        long userId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<SavedPostIds>> GetSavedPostIdsAsync(
        SavedPostIdsQuery request,
        long userId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PostCatalog>> ListSavedAsync(
        UserPostParams request,
        long userId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PostActionResult>> RecordViewAsync(
        PostTarget request,
        long? userId,
        string? ipAddress,
        string? userAgent,
        string? referrer,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PostCatalog>> ListHistoryAsync(
        UserPostParams request,
        long userId,
        CancellationToken cancellationToken = default);
    /// <summary>Removes what a reader left here, except the text of their comments, which stays without a name.</summary>
    Task<ServiceResult<PostActionResult>> ForgetAsync(long userId, CancellationToken cancellationToken = default);
}
