using Avro;
using Avro.Generic;
using Post.Infrastructure.Sinks;
using Post.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using System.Reflection;

namespace Tests;

public sealed class taxonomy_kafka_test
{
    private static readonly RecordSchema EnvelopeSchema = (RecordSchema)Schema.Parse("""
        {
          "type": "record",
          "name": "TaxonomyEnvelope",
          "fields": [
            {
              "name": "before",
              "type": ["null", {
                "type": "record",
                "name": "TaxonomyRow",
                "fields": [
                  { "name": "id", "type": "long" },
                  { "name": "name", "type": ["null", "string"] },
                  { "name": "title", "type": ["null", "string"] },
                  { "name": "slug", "type": "string" },
                  { "name": "description", "type": ["null", "string"] },
                  { "name": "parent_id", "type": ["null", "long"] },
                  { "name": "sort_order", "type": "int" },
                  { "name": "cover_media_id", "type": ["null", "long"] },
                  { "name": "is_active", "type": "boolean" },
                  { "name": "deleted_at", "type": ["null", "long"] }
                ]
              }],
              "default": null
            },
            { "name": "after", "type": ["null", "TaxonomyRow"], "default": null }
          ]
        }
        """);

    private static readonly RecordSchema RowSchema = (RecordSchema)((UnionSchema)EnvelopeSchema.Fields
        .Single(field => field.Name == "before").Schema).Schemas[1];

    [Fact]
    public void category_cdc_extracts_updates_and_soft_delete()
    {
        var before = Row(10, name: "Old", slug: "old", parentId: 1, sortOrder: 2, isActive: true);
        var after = Row(
            10,
            name: "New",
            slug: "new",
            parentId: 3,
            sortOrder: 4,
            isActive: false,
            deletedAt: 1);

        var result = Assert.Single(Extract<CategoryKafka, CategoryCdcEvent>(
            [Cdc("cdc.post.public.categories", before, after)]));

        Assert.Equal(10, result.Id);
        Assert.True(result.IsDeleted);
        Assert.Equal(CategoryActionType.Update, result.ActionType);
        Assert.Equal(
            ["Name", "Slug", "ParentId", "SortOrder", "IsActive"],
            result.Updates.Select(update => update.Field));
    }

    [Fact]
    public void tag_cdc_extracts_create_event()
    {
        var after = Row(20, name: "Tag", slug: "tag", isActive: true);

        var result = Assert.Single(Extract<TagKafka, TagCdcEvent>(
            [Cdc("cdc.post.public.tags", null, after)]));

        Assert.Equal(20, result.Id);
        Assert.False(result.IsDeleted);
        Assert.Equal(TagActionType.Create, result.ActionType);
        Assert.Empty(result.Updates);
    }

    [Fact]
    public void tag_cdc_extracts_all_searchable_updates()
    {
        var before = Row(21, name: "Old", slug: "old", description: "Before", isActive: true);
        var after = Row(21, name: "New", slug: "new", description: "After", isActive: false);

        var result = Assert.Single(Extract<TagKafka, TagCdcEvent>(
            [Cdc("cdc.post.public.tags", before, after)]));

        Assert.False(result.IsDeleted);
        Assert.Equal(TagActionType.Update, result.ActionType);
        Assert.Equal(
            ["Name", "Slug", "Description", "IsActive"],
            result.Updates.Select(update => update.Field));
    }

    [Fact]
    public void series_cdc_extracts_delete_tombstone()
    {
        var before = Row(30, title: "Series", slug: "series", coverMediaId: 84, isActive: true);

        var result = Assert.Single(Extract<SeriesKafka, SeriesCdcEvent>(
            [Cdc("cdc.post.public.series", before, null)]));

        Assert.Equal(30, result.Id);
        Assert.True(result.IsDeleted);
        Assert.Equal(SeriesActionType.Update, result.ActionType);
    }

    [Fact]
    public void series_cdc_extracts_all_searchable_updates()
    {
        var before = Row(
            31,
            title: "Old",
            slug: "old",
            description: "Before",
            coverMediaId: 1,
            isActive: true);
        var after = Row(
            31,
            title: "New",
            slug: "new",
            description: "After",
            coverMediaId: 2,
            isActive: false);

        var result = Assert.Single(Extract<SeriesKafka, SeriesCdcEvent>(
            [Cdc("cdc.post.public.series", before, after)]));

        Assert.False(result.IsDeleted);
        Assert.Equal(SeriesActionType.Update, result.ActionType);
        Assert.Equal(
            ["Title", "Slug", "Description", "CoverMediaId", "IsActive"],
            result.Updates.Select(update => update.Field));
    }

    [Fact]
    public void cdc_extractors_ignore_null_message_values()
    {
        var item = new ConsumeResult<GenericRecord, GenericRecord>
        {
            Message = new Message<GenericRecord, GenericRecord> { Value = null! }
        };

        Assert.Empty(Extract<CategoryKafka, CategoryCdcEvent>([item]));
        Assert.Empty(Extract<TagKafka, TagCdcEvent>([item]));
        Assert.Empty(Extract<SeriesKafka, SeriesCdcEvent>([item]));
    }

    private static IEnumerable<TEvent> Extract<TKafka, TEvent>(
        IEnumerable<ConsumeResult<GenericRecord, GenericRecord>> data)
    {
        var method = typeof(TKafka).GetMethod(
            "ExtractRecords",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"{typeof(TKafka).Name}.ExtractRecords was not found.");

        return Assert.IsAssignableFrom<IEnumerable<TEvent>>(method.Invoke(null, [data]));
    }

    private static ConsumeResult<GenericRecord, GenericRecord> Cdc(
        string topic,
        GenericRecord? before,
        GenericRecord? after)
    {
        var envelope = new GenericRecord(EnvelopeSchema);
        envelope.Add("before", before);
        envelope.Add("after", after);
        return new ConsumeResult<GenericRecord, GenericRecord>
        {
            Topic = topic,
            Message = new Message<GenericRecord, GenericRecord> { Value = envelope }
        };
    }

    private static GenericRecord Row(
        long id,
        string? name = null,
        string? title = null,
        string slug = "slug",
        string? description = null,
        long? parentId = null,
        int sortOrder = 0,
        long? coverMediaId = null,
        bool isActive = true,
        long? deletedAt = null)
    {
        var row = new GenericRecord(RowSchema);
        row.Add("id", id);
        row.Add("name", name);
        row.Add("title", title);
        row.Add("slug", slug);
        row.Add("description", description);
        row.Add("parent_id", parentId);
        row.Add("sort_order", sortOrder);
        row.Add("cover_media_id", coverMediaId);
        row.Add("is_active", isActive);
        row.Add("deleted_at", deletedAt);
        return row;
    }
}
