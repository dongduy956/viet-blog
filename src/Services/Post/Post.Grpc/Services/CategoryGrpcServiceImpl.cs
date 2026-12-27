using Contracts.Common;
using Contracts.Protos.Post;
using Contracts.Results;
using Post.Application.Interfaces;
using Grpc.Core;

namespace Post.Grpc.Services;

public class CategoryGrpcServiceImpl(
    ICategoryService categoryService,
    ICurrentUser currentUser) : CategoryGrpcService.CategoryGrpcServiceBase
{
    public override async Task<CategoryDetail> GetCategory(CategoryLookup request, ServerCallContext context)
    {
        var result = await categoryService.GetByIdAsync(request, context.CancellationToken);
        if (result.IsSuccess && !result.Value!.Category.IsActive && !currentUser.HasPermission("categories:1"))
            result = ServiceResult<CategoryDetail>.Failure(
                ServiceError.NotFound("Category not found", "category_not_found"));

        return result.ToGrpcResponse(response => response);
    }

    public override async Task<CategoryDetail> CreateCategory(CategoryCreation request, ServerCallContext context)
    {
        var result = await categoryService.CreateAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<CategoryDetail> UpdateCategory(CategoryUpdate request, ServerCallContext context)
    {
        var result = await categoryService.UpdateAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<DeleteCategoryResult> DeleteCategory(CategoryLookup request, ServerCallContext context)
    {
        var result = await categoryService.DeleteAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<BatchDeletionResult> DeleteCategories(BatchDeletion request, ServerCallContext context)
    {
        var result = await categoryService.DeleteManyAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<CategoryCatalog> GetCategoriesCatalog(CategoryParams request, ServerCallContext context)
    {
        var serviceRequest = request;
        if (!currentUser.HasPermission("categories:1"))
        {
            serviceRequest = request.Clone();
            serviceRequest.IsActive = true;
        }

        var result = await categoryService.ListAsync(serviceRequest, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }
}
