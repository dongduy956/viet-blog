using Contracts.Protos.Imports;
using Contracts.Protos.Post;
using Contracts.Results;

namespace Post.Application.Interfaces;

public interface ISeriesService
{
    Task<ServiceResult<SeriesDetail>> GetByIdAsync(
        SeriesLookup request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<SeriesDetail>> CreateAsync(
        SeriesCreation request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<SeriesDetail>> UpdateAsync(
        SeriesUpdate request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<DeleteSeriesResult>> DeleteAsync(
        SeriesLookup request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<BatchDeletionResult>> DeleteManyAsync(
        BatchDeletion request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<SeriesCatalog>> ListAsync(
        SeriesParams request,
        CancellationToken cancellationToken = default);
    Task<ImportBatchResult> ImportAsync(
        SeriesImportBatch request,
        CancellationToken cancellationToken = default);
}
