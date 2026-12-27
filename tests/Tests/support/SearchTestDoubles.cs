using System.Text.Json;
using Auth.Domain.Interfaces;
using Auth.Infrastructure.Sinks;
using Auth.Infrastructure.Sinks.Avro;
using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Sinks;
using Post.Infrastructure.Sinks.Avro;

namespace Tests;

internal static class SearchTestResults
{
    public static ElasticsearchSearchResult Page(params long[] ids) => new(ids.Length, ids,
        Hits: ids.Select(id => new ElasticsearchSearchHit(id,
            [JsonSerializer.SerializeToElement(1000L), JsonSerializer.SerializeToElement(id)])).ToArray());
}

internal sealed class RecordingUserSearch : IUserSearchService
{
    public ElasticsearchSearchResult Result { get; set; } = SearchTestResults.Page();
    public JsonElement Request { get; private set; }
    public int Calls { get; private set; }

    public Task<ElasticsearchSearchResult> SearchAsync(
        object body,
        object? routing = null,
        CancellationToken cancellationToken = default)
    {
        Request = JsonSerializer.SerializeToElement(body);
        Calls++;
        return Task.FromResult(Result);
    }

    public Task EnsureCreatedAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task EnsureDeletedAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task RefreshAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task<IEnumerable<(EntityKey Key, UserSearch? Value)>> GetAggregateDataAsync(long? sinceId, int size) =>
        throw new NotSupportedException();
    public Task<IEnumerable<(EntityKey Key, UserSearch? Value)>> GetAggregateDataAsync(params UserCdcEvent[] events) =>
        throw new NotSupportedException();
    public Task<int> IndexToElsAsync(IEnumerable<(EntityKey Key, UserSearch? Value)> data) =>
        throw new NotSupportedException();
}

internal sealed class RecordingPostSearch : IPostSearchService
{
    public Queue<ElasticsearchSearchResult> Results { get; } = new();
    public ElasticsearchSearchResult Result { get; set; } = SearchTestResults.Page();
    public JsonElement Request { get; private set; }
    public List<JsonElement> Requests { get; } = [];
    public int Calls { get; private set; }

    public Task<ElasticsearchSearchResult> SearchAsync(
        object body,
        object? routing = null,
        CancellationToken cancellationToken = default)
    {
        Request = JsonSerializer.SerializeToElement(body);
        Requests.Add(Request);
        Calls++;
        return Task.FromResult(Results.Count > 0 ? Results.Dequeue() : Result);
    }

    public Task EnsureCreatedAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task EnsureDeletedAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task RefreshAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task<IEnumerable<(EntityKey Key, PostSearch? Value)>> GetAggregateDataAsync(long? sinceId, int size) =>
        throw new NotSupportedException();
    public Task<IEnumerable<(EntityKey Key, PostSearch? Value)>> GetAggregateDataAsync(params PostCdcEvent[] events) =>
        throw new NotSupportedException();
    public Task<int> IndexToElsAsync(IEnumerable<(EntityKey Key, PostSearch? Value)> data) =>
        throw new NotSupportedException();
}

internal sealed class RecordingMediaClient : IMediaGrpcClientService
{
    public int BatchCalls { get; private set; }
    public int SingleCalls { get; private set; }
    public long[] FileIds { get; private set; } = [];
    public long UploaderId { get; private set; }
    public List<MediaUploadResult> Files { get; set; } = [];
    public MediaUploadResult Upload { get; set; } = new(99, "/avatar-99.png");

    public Task<MediaUploadResult?> UploadAvatarAsync(
        byte[] fileContent,
        string fileName,
        string mimeType,
        long uploaderId,
        CancellationToken cancellationToken = default)
    {
        UploaderId = uploaderId;
        return Task.FromResult<MediaUploadResult?>(Upload);
    }

    public Task<MediaUploadResult?> GetFileAsync(long fileId, CancellationToken cancellationToken = default)
    {
        SingleCalls++;
        return Task.FromResult(Files.FirstOrDefault(file => file.FileId == fileId));
    }

    public Task<List<MediaUploadResult>> GetFilesAsync(
        IReadOnlyCollection<long> fileIds,
        CancellationToken cancellationToken = default)
    {
        BatchCalls++;
        FileIds = fileIds.ToArray();
        return Task.FromResult(Files.Where(file => fileIds.Contains(file.FileId)).ToList());
    }
}
