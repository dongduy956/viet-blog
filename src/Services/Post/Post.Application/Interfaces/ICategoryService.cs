using Contracts.Protos.Imports;
using Contracts.Protos.Post;
using Contracts.Results;
using ProtoBuf;

namespace Post.Application.Interfaces;

public interface ICategoryService
{
    Task<ServiceResult<CategoryDetail>> GetByIdAsync(
        CategoryLookup request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<CategoryDetail>> CreateAsync(
        CategoryCreation request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<CategoryDetail>> UpdateAsync(
        CategoryUpdate request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<DeleteCategoryResult>> DeleteAsync(
        CategoryLookup request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<BatchDeletionResult>> DeleteManyAsync(
        BatchDeletion request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<CategoryCatalog>> ListAsync(
        CategoryParams request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<CategoryCatalog>> GetPublicAsync(
        TaxonomyQuery request,
        CancellationToken cancellationToken = default);
    Task<ImportBatchResult> ImportAsync(
        CategoryImportBatch request,
        CancellationToken cancellationToken = default);
}

[ProtoContract]
public class CategoryPayload
{
    [ProtoMember(1)]
    public int SortOrder { get; set; }

    [ProtoMember(2)]
    public long LastId { get; set; }
}
