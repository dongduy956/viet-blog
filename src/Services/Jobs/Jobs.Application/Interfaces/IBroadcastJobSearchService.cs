using Jobs.Domain.Interfaces;

namespace Jobs.Application.Interfaces;

public interface IBroadcastJobSearchService
{
    Task<IReadOnlyList<long>> SearchIdsAsync(
        BroadcastJobQuery query,
        CancellationToken cancellationToken = default);
}
