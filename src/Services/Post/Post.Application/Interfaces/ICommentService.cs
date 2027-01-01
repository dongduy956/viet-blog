using Contracts.Protos.Post;
using Contracts.Results;

namespace Post.Application.Interfaces;

public interface ICommentService
{
    Task<ServiceResult<CreatedComment>> CreateAsync(
        CommentCreation request,
        long userId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<CommentCatalog>> ListAsync(
        CommentParams request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<CommentCatalog>> ListAdminAsync(
        AdminCommentParams request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<CommentCatalog>> ListMineAsync(
        MyCommentsQuery request,
        long userId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<CommentDetail>> UpdateStatusAsync(
        CommentStatusUpdate request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<CommentModerationResult>> UpdateStatusesAsync(
        CommentBatchStatusUpdate request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<DeleteCommentResult>> DeleteAsync(
        CommentLookup request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<BatchDeletionResult>> DeleteManyAsync(
        BatchDeletion request,
        CancellationToken cancellationToken = default);
}
