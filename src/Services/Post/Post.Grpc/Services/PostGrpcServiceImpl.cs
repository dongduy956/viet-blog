using Contracts.Common;
using Contracts.Protos.Post;
using Contracts.Results;
using Post.Application.Interfaces;
using Post.Application.Services;
using Grpc.Core;

namespace Post.Grpc.Services;

public class PostGrpcServiceImpl(
    IPostService postService,
    ICommentService commentService,
    IPostEngagementService engagementService,
    ICategoryService categoryService,
    ITagService tagService,
    IPublicContentService publicContentService,
    ICurrentUser currentUser) : PostGrpcService.PostGrpcServiceBase
{
    private bool MayPublish => currentUser.HasPermission("posts:16");

    private static PostDetail PublishPermissionRequired() =>
        ServiceResult<PostDetail>.Failure(PostService.PublishPermissionRequired).ToGrpcResponse(response => response);

    /// <summary>Without the publish permission a person works only on their own posts.</summary>
    private async Task<bool> MayChangeAsync(IReadOnlyCollection<long> postIds, ServerCallContext context) =>
        MayPublish || await postService.BelongToAsync(postIds, currentUser.UserId, context.CancellationToken);

    public override async Task<PostDetail> GetPost(
        PostLookup request,
        ServerCallContext context)
    {
        var result = await postService.GetByIdAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PostDetail> GetPublicPost(
        PostLookup request,
        ServerCallContext context)
    {
        var result = await postService.GetPublicAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PostCatalog> ListPublicPosts(
        PublicPostParams request,
        ServerCallContext context)
    {
        var result = await postService.ListPublicAsync(request, null, null, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PostCatalog> ListPosts(
        PostParams request,
        ServerCallContext context)
    {
        var result = await postService.ListAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PostDetail> CreatePost(
        PostCreation request,
        ServerCallContext context)
    {
        if (!MayPublish && (request.PublishAt != null ||
                await postService.ChangesStatusAsync(request.Status, cancellationToken: context.CancellationToken)))
            return PublishPermissionRequired();

        // Whoever is signed in is the author, whatever the request says.
        request.AuthorId = currentUser.UserId;
        var result = await postService.CreateAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PostDetail> UpdatePost(
        PostUpdate request,
        ServerCallContext context)
    {
        if (!await MayChangeAsync([request.Id], context))
            return ServiceResult<PostDetail>.Failure(PostService.OwnPostsOnly).ToGrpcResponse(response => response);
        if (!MayPublish && (request.PublishAt != null ||
                await postService.ChangesStatusAsync(request.Status, request.Id, context.CancellationToken)))
            return PublishPermissionRequired();

        var result = await postService.UpdateAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<DeletePostResult> DeletePost(
        PostLookup request,
        ServerCallContext context)
    {
        if (!await MayChangeAsync([request.Id], context))
            return ServiceResult<DeletePostResult>.Failure(PostService.OwnPostsOnly).ToGrpcResponse(response => response);
        var result = await postService.DeleteAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<BatchDeletionResult> DeletePosts(
        BatchDeletion request,
        ServerCallContext context)
    {
        if (!await MayChangeAsync(request.Ids, context))
            return ServiceResult<BatchDeletionResult>.Failure(PostService.OwnPostsOnly).ToGrpcResponse(response => response);
        var result = await postService.DeleteManyAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PostCatalog> ListDeletedPosts(DeletedPostsQuery request, ServerCallContext context)
    {
        var result = await postService.ListDeletedAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PostDetail> RestorePost(PostLookup request, ServerCallContext context)
    {
        if (!await MayChangeAsync([request.Id], context))
            return ServiceResult<PostDetail>.Failure(PostService.OwnPostsOnly).ToGrpcResponse(response => response);
        var result = await postService.RestoreAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PostRevisionCatalog> ListPostRevisions(PostLookup request, ServerCallContext context)
    {
        var result = await postService.ListRevisionsAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PostRevisionDetail> GetPostRevision(PostRevisionLookup request, ServerCallContext context)
    {
        var result = await postService.GetRevisionAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<CommentDetail> UpdateMyComment(CommentEdit request, ServerCallContext context)
    {
        var result = await commentService.UpdateMineAsync(request, currentUser.UserId, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<DeleteCommentResult> DeleteMyComment(CommentLookup request, ServerCallContext context)
    {
        var result = await commentService.DeleteMineAsync(request, currentUser.UserId, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<CommentLikeResult> LikeComment(CommentLookup request, ServerCallContext context)
    {
        var result = await commentService.SetLikeAsync(request, currentUser.UserId, true, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<CommentLikeResult> UnlikeComment(CommentLookup request, ServerCallContext context)
    {
        var result = await commentService.SetLikeAsync(request, currentUser.UserId, false, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PostActionResult> ReportComment(CommentReport request, ServerCallContext context)
    {
        var result = await commentService.ReportAsync(request, currentUser.UserId, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PostActionResult> ForgetMe(ForgetMeRequest request, ServerCallContext context)
    {
        var result = await engagementService.ForgetAsync(currentUser.UserId, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<CreatedComment> CreateComment(
        CommentCreation request,
        ServerCallContext context)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId <= 0)
            return ServiceResult<CreatedComment>.Failure(ServiceError.Unauthorized())
                .ToGrpcResponse(response => response);

        var result = await commentService.CreateAsync(
            request,
            currentUser.UserId,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<CommentCatalog> ListComments(
        CommentParams request,
        ServerCallContext context)
    {
        var result = await commentService.ListAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<CommentCatalog> ListMyComments(
        MyCommentsQuery request,
        ServerCallContext context)
    {
        var result = await commentService.ListMineAsync(request, currentUser.UserId, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<CommentCatalog> ListAdminComments(
        AdminCommentParams request,
        ServerCallContext context)
    {
        var result = await commentService.ListAdminAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<CommentDetail> UpdateCommentStatus(
        CommentStatusUpdate request,
        ServerCallContext context)
    {
        var result = await commentService.UpdateStatusAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<CommentModerationResult> UpdateCommentStatuses(
        CommentBatchStatusUpdate request,
        ServerCallContext context)
    {
        var result = await commentService.UpdateStatusesAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<DeleteCommentResult> DeleteComment(
        CommentLookup request,
        ServerCallContext context)
    {
        var result = await commentService.DeleteAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<BatchDeletionResult> DeleteComments(
        BatchDeletion request,
        ServerCallContext context)
    {
        var result = await commentService.DeleteManyAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<CategoryCatalog> GetCategories(
        TaxonomyQuery request,
        ServerCallContext context)
    {
        var result = await categoryService.GetPublicAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<TagCatalog> GetTags(
        TaxonomyQuery request,
        ServerCallContext context)
    {
        var result = await tagService.GetPublicAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PostActionResult> SavePost(
        PostTarget request,
        ServerCallContext context)
    {
        var result = await engagementService.SaveAsync(
            request,
            currentUser.UserId,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PostActionResult> UnsavePost(
        PostTarget request,
        ServerCallContext context)
    {
        var result = await engagementService.UnsaveAsync(
            request,
            currentUser.UserId,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<SavedPostIds> GetSavedPostIds(
        SavedPostIdsQuery request,
        ServerCallContext context)
    {
        var result = await engagementService.GetSavedPostIdsAsync(
            request,
            currentUser.UserId,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PostCatalog> ListSavedPosts(
        UserPostParams request,
        ServerCallContext context)
    {
        var result = await engagementService.ListSavedAsync(
            request,
            currentUser.UserId,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PostActionResult> RecordPostView(
        PostTarget request,
        ServerCallContext context)
    {
        var httpContext = context.GetHttpContext();
        var result = await engagementService.RecordViewAsync(
            request,
            currentUser.IsAuthenticated ? currentUser.UserId : null,
            httpContext.Connection.RemoteIpAddress?.ToString(),
            httpContext.Request.Headers.UserAgent.FirstOrDefault(),
            httpContext.Request.Headers.Referer.FirstOrDefault(),
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PostCatalog> ListReadingHistory(
        UserPostParams request,
        ServerCallContext context)
    {
        var result = await engagementService.ListHistoryAsync(
            request,
            currentUser.UserId,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<ContentOverviewSummary> GetContentOverview(
        ContentOverviewQuery request,
        ServerCallContext context)
    {
        var result = await publicContentService.GetOverviewAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<MostViewedPosts> ListMostViewedPosts(
        MostViewedPostsQuery request,
        ServerCallContext context)
    {
        var result = await publicContentService.GetMostViewedAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<ReadingReport> GetReadingReport(
        ReadingReportQuery request,
        ServerCallContext context)
    {
        var result = await publicContentService.GetReadingReportAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<ReaderDashboardSummary> GetReaderDashboard(
        ReaderDashboardQuery request,
        ServerCallContext context)
    {
        var result = await publicContentService.GetDashboardAsync(
            request,
            currentUser.UserId,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PostActionResult> RecordReadingProgress(
        ReadingProgressUpdate request,
        ServerCallContext context)
    {
        var result = await publicContentService.RecordProgressAsync(
            request,
            currentUser.UserId,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }
}
