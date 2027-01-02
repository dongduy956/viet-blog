using Contracts.Protos.Post;
using Contracts.Results;

namespace Post.Application.Interfaces;

/// <summary>Management of short links by staff.</summary>
public interface IShortLinkService
{
    Task<ServiceResult<ShortLinkDetail>> GetAsync(ShortLinkLookup request, CancellationToken cancellationToken = default);
    Task<ServiceResult<ShortLinkCatalog>> ListAsync(ShortLinkParams request, CancellationToken cancellationToken = default);
    Task<ServiceResult<ShortLinkStats>> GetStatsAsync(ShortLinkStatsQuery request, CancellationToken cancellationToken = default);
    Task<ServiceResult<ShortLinkDetail>> CreateAsync(ShortLinkCreation request, long userId, CancellationToken cancellationToken = default);
    Task<ServiceResult<ShortLinkDetail>> UpdateAsync(ShortLinkUpdate request, CancellationToken cancellationToken = default);
    Task<ServiceResult<DeleteShortLinkResult>> DeleteAsync(ShortLinkLookup request, CancellationToken cancellationToken = default);
    Task<ServiceResult<BatchDeletionResult>> DeleteManyAsync(BatchDeletion request, CancellationToken cancellationToken = default);
}

/// <summary>What visitors of the public site do with short links.</summary>
public interface IShortLinkVisitService
{
    Task<ServiceResult<ShortLinkOutcome>> OpenAsync(ShortLinkVisit request, CancellationToken cancellationToken = default);
    Task<ServiceResult<ShortLinkOutcome>> UnlockAsync(ShortLinkUnlock request, CancellationToken cancellationToken = default);
    Task<ServiceResult<SharedLink>> ShareAsync(ShareTarget request, CancellationToken cancellationToken = default);
}
