using System.Reflection;
using Avro;
using Avro.Generic;
using Confluent.Kafka;
using Post.Infrastructure.Sinks;
using Post.Infrastructure.Sinks.Avro;

namespace Tests;

public sealed class comment_kafka_test
{
    private static readonly RecordSchema EnvelopeSchema = (RecordSchema)Schema.Parse("""
        {
          "type": "record",
          "name": "CommentEnvelope",
          "fields": [
            {
              "name": "before",
              "type": ["null", {
                "type": "record",
                "name": "CommentRow",
                "fields": [
                  { "name": "id", "type": "long" },
                  { "name": "deleted_at", "type": ["null", "long"] }
                ]
              }],
              "default": null
            },
            { "name": "after", "type": ["null", "CommentRow"], "default": null }
          ]
        }
        """);

    private static readonly RecordSchema RowSchema = (RecordSchema)((UnionSchema)EnvelopeSchema.Fields
        .Single(field => field.Name == "before").Schema).Schemas[1];

    [Fact]
    public void extracts_create_event()
    {
        var result = Assert.Single(Extract([Cdc(null, Row(10))]));

        Assert.Equal(10, result.Id);
        Assert.False(result.IsDeleted);
        Assert.Equal(CommentActionType.Create, result.ActionType);
    }

    [Fact]
    public void extracts_update_event()
    {
        var result = Assert.Single(Extract([Cdc(Row(20), Row(20))]));

        Assert.Equal(20, result.Id);
        Assert.False(result.IsDeleted);
        Assert.Equal(CommentActionType.Update, result.ActionType);
    }

    [Fact]
    public void soft_delete_is_deleted()
    {
        var result = Assert.Single(Extract([Cdc(Row(30), Row(30, deletedAt: 1))]));

        Assert.Equal(30, result.Id);
        Assert.True(result.IsDeleted);
        Assert.Equal(CommentActionType.Update, result.ActionType);
    }

    [Fact]
    public void hard_delete_is_deleted()
    {
        var result = Assert.Single(Extract([Cdc(Row(40), null)]));

        Assert.Equal(40, result.Id);
        Assert.True(result.IsDeleted);
        Assert.Equal(CommentActionType.Update, result.ActionType);
    }

    [Fact]
    public void ignores_null_message_values()
    {
        var item = new ConsumeResult<GenericRecord, GenericRecord>
        {
            Message = new Message<GenericRecord, GenericRecord> { Value = null! }
        };

        Assert.Empty(Extract([item]));
    }

    private static IEnumerable<CommentCdcEvent> Extract(
        IEnumerable<ConsumeResult<GenericRecord, GenericRecord>> data)
    {
        var method = typeof(CommentKafka).GetMethod(
            "ExtractRecords",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("CommentKafka.ExtractRecords was not found.");

        return Assert.IsAssignableFrom<IEnumerable<CommentCdcEvent>>(method.Invoke(null, [data]));
    }

    private static ConsumeResult<GenericRecord, GenericRecord> Cdc(
        GenericRecord? before,
        GenericRecord? after)
    {
        var envelope = new GenericRecord(EnvelopeSchema);
        envelope.Add("before", before);
        envelope.Add("after", after);
        return new ConsumeResult<GenericRecord, GenericRecord>
        {
            Topic = "cdc.post.public.comments",
            Message = new Message<GenericRecord, GenericRecord> { Value = envelope }
        };
    }

    private static GenericRecord Row(long id, long? deletedAt = null)
    {
        var row = new GenericRecord(RowSchema);
        row.Add("id", id);
        row.Add("deleted_at", deletedAt);
        return row;
    }
}
