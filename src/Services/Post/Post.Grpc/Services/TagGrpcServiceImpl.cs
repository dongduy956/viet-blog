using Contracts.Common;
using Contracts.Protos.Post;
using Contracts.Results;
using Post.Application.Interfaces;
using Grpc.Core;

namespace Post.Grpc.Services;

public class TagGrpcServiceImpl(
    ITagService tagService,
    ICurrentUser currentUser) : TagGrpcService.TagGrpcServiceBase
{
    public override async Task<TagDetail> GetTag(TagLookup request, ServerCallContext context)
    {
        var result = await tagService.GetByIdAsync(request, context.CancellationToken);
        if (result.IsSuccess && !result.Value!.Tag.IsActive && !currentUser.HasPermission("tags:1"))
            result = ServiceResult<TagDetail>.Failure(
                ServiceError.NotFound("Tag not found", "tag_not_found"));

        return result.ToGrpcResponse(response => response);
    }

    public override async Task<TagDetail> CreateTag(
        TagCreation request,
        ServerCallContext context)
    {
        var result = await tagService.CreateAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<TagDetail> UpdateTag(
        TagUpdate request,
        ServerCallContext context)
    {
        var result = await tagService.UpdateAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<DeleteTagResult> DeleteTag(
        TagLookup request,
        ServerCallContext context)
    {
        var result = await tagService.DeleteAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<BatchDeletionResult> DeleteTags(
        BatchDeletion request,
        ServerCallContext context)
    {
        var result = await tagService.DeleteManyAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<TagCatalog> GetTagsCatalog(
        TagParams request,
        ServerCallContext context)
    {
        var serviceRequest = request;
        if (!currentUser.HasPermission("tags:1"))
        {
            serviceRequest = request.Clone();
            serviceRequest.IsActive = true;
        }

        var result = await tagService.ListAsync(serviceRequest, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }
}
