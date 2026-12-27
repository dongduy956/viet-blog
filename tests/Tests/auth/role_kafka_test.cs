using Avro;
using Avro.Generic;
using Auth.Infrastructure.Sinks;
using Auth.Infrastructure.Sinks.Avro;
using Confluent.Kafka;

namespace Tests;

public sealed class role_kafka_test
{
    private static readonly RecordSchema EnvelopeSchema = (RecordSchema)Schema.Parse("""
        {
          "type": "record",
          "name": "RoleEnvelope",
          "fields": [
            {
              "name": "before",
              "type": ["null", {
                "type": "record",
                "name": "RoleRow",
                "fields": [
                  { "name": "id", "type": "long" },
                  { "name": "code", "type": "string" },
                  { "name": "name", "type": "string" },
                  { "name": "description", "type": ["null", "string"], "default": null },
                  { "name": "is_system", "type": "boolean" },
                  { "name": "is_active", "type": "boolean" },
                  { "name": "grant_all_permissions", "type": "boolean" },
                  { "name": "deleted_at", "type": ["null", "long"], "default": null }
                ]
              }],
              "default": null
            },
            { "name": "after", "type": ["null", "RoleRow"], "default": null }
          ]
        }
        """);

    private static readonly RecordSchema RowSchema = (RecordSchema)((UnionSchema)EnvelopeSchema.Fields
        .Single(field => field.Name == "before").Schema).Schemas[1];

    [Fact]
    public void grant_all_permissions_change_is_included_in_updates()
    {
        var result = Assert.Single(RoleKafka.ExtractRecords(
        [
            Cdc(
                Row(grantAllPermissions: false),
                Row(grantAllPermissions: true))
        ]));

        Assert.False(result.IsDeleted);
        Assert.Equal(ActionType.Update, result.ActionType);
        var update = Assert.Single(result.Updates);
        Assert.Equal("GrantAllPermissions", update.Field);
        Assert.Equal("False", update.Before);
        Assert.Equal("True", update.After);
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
            Topic = "cdc.auth.public.roles",
            Message = new Message<GenericRecord, GenericRecord> { Value = envelope }
        };
    }

    private static GenericRecord Row(bool grantAllPermissions)
    {
        var row = new GenericRecord(RowSchema);
        row.Add("id", 10L);
        row.Add("code", "admin");
        row.Add("name", "Admin");
        row.Add("description", null);
        row.Add("is_system", false);
        row.Add("is_active", true);
        row.Add("grant_all_permissions", grantAllPermissions);
        row.Add("deleted_at", null);
        return row;
    }
}
