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
    Task<ServiceResult<CommentDetail>> UpdateMineAsync(
        CommentEdit request,
        long userId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<DeleteCommentResult>> DeleteMineAsync(
        CommentLookup request,
        long userId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<CommentLikeResult>> SetLikeAsync(
        CommentLookup request,
        long userId,
        bool liked,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PostActionResult>> ReportAsync(
        CommentReport request,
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
