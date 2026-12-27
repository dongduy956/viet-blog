using Post.Infrastructure.Sinks.Avro;
using System.Text.Json;
using Confluent.Kafka;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Microsoft.Extensions.Options;
using Reporting.Domain.Entities;

namespace Reporting.Infrastructure.Projections.Post;

public sealed class PostProjectionConsumer(
    IOptions<KafkaOption> kafkaOptions,
    ReportingMirrorService<ReportPostEntity> mirror)
    : KafkaSink<EntityKey, PostSearch>(
        nameof(PostProjectionConsumer),
        kafkaOptions.Value,
        batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["post.Posts"];

    protected override Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, PostSearch>> messages,
        CancellationToken cancellationToken) =>
        mirror.ApplyAsync(messages, record => new ReportPostEntity
        {
            Id = record.Id,
            AuthorId = record.AuthorId,
            CategoryId = record.CategoryId,
            CategoryName = record.CategoryName,
            Title = record.Title,
            Slug = record.Slug,
            Status = record.Status,
            ViewCount = record.ViewCount,
            SaveCount = record.SavedBy?.Count ?? 0,
            ViewerCount = record.ViewedBy?.Count ?? 0,
            ReadingTimeMinutes = record.ReadingTimeMinutes,
            IsFeatured = record.IsFeatured,
            PublishedAt = record.PublishedAt is long published ? new DateTime(published, DateTimeKind.Utc) : null,
            CreatedAt = new DateTime(record.CreatedAt, DateTimeKind.Utc),
            EntityUpdatedAt = new DateTime(record.UpdatedAt, DateTimeKind.Utc),
            CategoryIdsJson = JsonSerializer.Serialize(record.CategoryIds ?? [], JsonSerializerOptions.Web),
            CategorySlugsJson = JsonSerializer.Serialize(record.CategorySlugs ?? [], JsonSerializerOptions.Web),
            TagIdsJson = JsonSerializer.Serialize(record.TagIds ?? [], JsonSerializerOptions.Web),
            AllTagIdsJson = JsonSerializer.Serialize(record.AllTagIds is { Count: > 0 } ? record.AllTagIds : record.TagIds ?? [], JsonSerializerOptions.Web),
            TagNamesJson = JsonSerializer.Serialize(record.TagNames ?? [], JsonSerializerOptions.Web),
            TagSlugsJson = JsonSerializer.Serialize(record.TagSlugs ?? [], JsonSerializerOptions.Web),
            SeriesIdsJson = JsonSerializer.Serialize(record.SeriesIds ?? [], JsonSerializerOptions.Web),
            AllSeriesIdsJson = JsonSerializer.Serialize(record.AllSeriesIds is { Count: > 0 } ? record.AllSeriesIds : record.SeriesIds ?? [], JsonSerializerOptions.Web),
            SeriesTitlesJson = JsonSerializer.Serialize(record.SeriesTitles ?? [], JsonSerializerOptions.Web),
            SavedByJson = JsonSerializer.Serialize(record.SavedBy?.Select(value => new { value.UserId, value.SavedAt }) ?? [], JsonSerializerOptions.Web),
            ViewedByJson = JsonSerializer.Serialize(record.ViewedBy?.Select(value => new { value.UserId, value.ViewedAt, value.ReadingProgress }) ?? [], JsonSerializerOptions.Web)
        }, cancellationToken);
}
