using Contracts.Protos.Imports;
using Contracts.Protos.Post;
using Contracts.Results;

namespace Post.Application.Interfaces;

public interface ITagService
{
    Task<ServiceResult<TagDetail>> GetByIdAsync(
        TagLookup request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<TagDetail>> CreateAsync(
        TagCreation request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<TagDetail>> UpdateAsync(
        TagUpdate request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<DeleteTagResult>> DeleteAsync(
        TagLookup request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<BatchDeletionResult>> DeleteManyAsync(
        BatchDeletion request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<TagCatalog>> ListAsync(
        TagParams request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<TagCatalog>> GetPublicAsync(
        TaxonomyQuery request,
        CancellationToken cancellationToken = default);
    Task<ImportBatchResult> ImportAsync(
        TagImportBatch request,
        CancellationToken cancellationToken = default);
}
