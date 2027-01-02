using Contracts.Protos.Imports;
using Contracts.Protos.Post;
using Contracts.Results;

namespace Post.Application.Interfaces;

public interface IPostService
{
    Task<ServiceResult<PostDetail>> GetByIdAsync(
        PostLookup request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PostDetail>> GetPublicAsync(
        PostLookup request,
        CancellationToken cancellationToken = default);
    /// <summary>Whether saving the post with this status would change its status. A new post counts as a draft.</summary>
    Task<bool> ChangesStatusAsync(
        string status,
        long? postId = null,
        CancellationToken cancellationToken = default);
    /// <summary>Whether none of these posts has another author. Posts that do not exist are ignored.</summary>
    Task<bool> BelongToAsync(
        IReadOnlyCollection<long> postIds,
        long userId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PostCatalog>> ListDeletedAsync(
        DeletedPostsQuery request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PostDetail>> RestoreAsync(
        PostLookup request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PostRevisionCatalog>> ListRevisionsAsync(
        PostLookup request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PostRevisionDetail>> GetRevisionAsync(
        PostRevisionLookup request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PostDetail>> CreateAsync(
        PostCreation request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PostDetail>> UpdateAsync(
        PostUpdate request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<DeletePostResult>> DeleteAsync(
        PostLookup request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<BatchDeletionResult>> DeleteManyAsync(
        BatchDeletion request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PostCatalog>> ListAsync(
        PostParams request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PostCatalog>> ListPublicAsync(
        PublicPostParams request,
        long? savedByUserId,
        long? viewedByUserId,
        CancellationToken cancellationToken = default);
    Task<ImportBatchResult> ImportAsync(
        PostImportBatch request,
        CancellationToken cancellationToken = default);
}
