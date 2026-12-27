using Contracts.Common;

namespace Tests;

internal sealed class TestExportRelationResolver : IExportRelationResolver
{
    public Task<IReadOnlyDictionary<long, string>> GetUserNamesAsync(
        IEnumerable<long> userIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<long, string>>(
            userIds.Where(id => id > 0).Distinct().ToDictionary(id => id, id => $"User {id}"));

    public Task<IReadOnlyDictionary<long, string>> GetMediaNamesAsync(
        IEnumerable<long> mediaIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<long, string>>(
            mediaIds.Where(id => id > 0).Distinct().ToDictionary(id => id, id => $"Media {id}"));
}
