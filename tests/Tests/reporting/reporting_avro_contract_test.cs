using System.Text.Json.Nodes;
using Avro;
using Avro.IO;
using Avro.Specific;
using Reporting.Infrastructure.Persistence;
using Auth.Infrastructure.Sinks.Avro;
using Post.Infrastructure.Sinks.Avro;

namespace Tests;

[Collection("reporting_api")]
public sealed class reporting_avro_contract_test
{
    [Fact]
    public void older_post_writer_without_aggregate_taxonomy_fields_deserializes_to_typed_record()
    {
        var writerSchema = WithoutTrailingFields(PostSearch._SCHEMA, 2);
        var record = new PostSearch
        {
            Id = 1, AuthorId = 2, Title = "Post", Slug = "post", Status = "published",
            CreatedAt = DateTime.UtcNow.Ticks, UpdatedAt = DateTime.UtcNow.Ticks,
            TagIds = [3], TagNames = ["Kafka"], SeriesIds = [4], SeriesTitles = ["Series"],
            CategoryIds = [], CategorySlugs = [], TagSlugs = [], SavedBy = [], ViewedBy = []
        };

        var decoded = ReadOlderRecord(writerSchema, PostSearch._SCHEMA, record);

        Assert.Equal([3L], decoded.TagIds);
        Assert.Equal([4L], decoded.SeriesIds);
        Assert.Empty(decoded.AllTagIds);
        Assert.Empty(decoded.AllSeriesIds);
    }

    [Fact]
    public void older_user_writer_without_followers_deserializes_to_typed_record()
    {
        var writerSchema = WithoutTrailingFields(UserSearch._SCHEMA, 1);
        var record = new UserSearch
        {
            Id = 1, Email = "reader@example.com", Username = "reader", DisplayName = "Reader",
            CreatedAt = DateTime.UtcNow.Ticks, UpdatedAt = DateTime.UtcNow.Ticks,
            RoleIds = [], RoleCodes = [], RoleNames = []
        };

        var decoded = ReadOlderRecord(writerSchema, UserSearch._SCHEMA, record);

        Assert.Equal("reader@example.com", decoded.Email);
        Assert.Empty(decoded.Followers);
    }

    [Fact]
    public void older_user_writer_defaults_missing_confirmation_and_login()
    {
        var writerSchema = WithoutFields(UserSearch._SCHEMA, "IsEmailConfirmed", "LastLoginAt");
        var record = new UserSearch
        {
            Id = 1, Email = "reader@example.com", Username = "reader", DisplayName = "Reader",
            CreatedAt = DateTime.UtcNow.Ticks, UpdatedAt = DateTime.UtcNow.Ticks,
            RoleIds = [], RoleCodes = [], RoleNames = [], Followers = []
        };

        var decoded = ReadOlderRecord(writerSchema, UserSearch._SCHEMA, record);

        Assert.False(decoded.IsEmailConfirmed);
        Assert.Null(decoded.LastLoginAt);
    }

    [Fact]
    public void older_role_writer_defaults_missing_grant_all_permissions()
    {
        var writerSchema = WithoutFields(Role._SCHEMA, "GrantAllPermissions");
        var record = new Role
        {
            Id = 2, Code = "editor", Name = "Editor", IsActive = true,
            CreatedAt = DateTime.UtcNow.Ticks, UpdatedAt = DateTime.UtcNow.Ticks, Updates = []
        };

        var decoded = ReadOlderRecord(writerSchema, Role._SCHEMA, record);

        Assert.Equal("editor", decoded.Code);
        Assert.False(decoded.GrantAllPermissions);
    }

    [Fact]
    public void older_broadcast_writer_defaults_missing_result_counts()
    {
        var writerSchema = WithoutFields(Jobs.Infrastructure.Sinks.Avro.BroadcastJob._SCHEMA, "Succeeded", "Failed");
        var now = DateTime.UtcNow.Ticks;
        var record = new Jobs.Infrastructure.Sinks.Avro.BroadcastJob
        {
            Id = 3, RequestedBy = 1, Status = "completed", Progress = 10,
            Attempts = 1, IsScheduled = false, CreatedAt = now, UpdatedAt = now,
            Channel = "email", Subject = "Broadcast", RecipientCount = 10, Updates = []
        };

        var decoded = ReadOlderRecord(writerSchema, record.Schema, record);

        Assert.Equal(0, decoded.Succeeded);
        Assert.Equal(0, decoded.Failed);
    }

    private static RecordSchema WithoutTrailingFields(Schema schema, int count)
    {
        var json = JsonNode.Parse(schema.ToString())!.AsObject();
        var fields = json["fields"]!.AsArray();
        for (var i = 0; i < count; i++)
            fields.RemoveAt(fields.Count - 1);
        return (RecordSchema)Schema.Parse(json.ToJsonString());
    }

    private static RecordSchema WithoutFields(Schema schema, params string[] names)
    {
        var json = JsonNode.Parse(schema.ToString())!.AsObject();
        var fields = json["fields"]!.AsArray();
        for (var i = fields.Count - 1; i >= 0; i--)
        {
            if (names.Contains(fields[i]!["name"]!.GetValue<string>()))
                fields.RemoveAt(i);
        }
        return (RecordSchema)Schema.Parse(json.ToJsonString());
    }

    private static T ReadOlderRecord<T>(RecordSchema writerSchema, Schema readerSchema, T record)
        where T : ISpecificRecord
    {
        using var stream = new MemoryStream();
        new SpecificDatumWriter<OldWriterRecord<T>>(writerSchema)
            .Write(new OldWriterRecord<T>(record, writerSchema), new BinaryEncoder(stream));
        stream.Position = 0;
        return new SpecificDatumReader<T>(writerSchema, readerSchema)
            .Read(default!, new BinaryDecoder(stream));
    }

    private sealed class OldWriterRecord<T>(T record, RecordSchema writerSchema) : ISpecificRecord
        where T : ISpecificRecord
    {
        public Schema Schema => writerSchema;

        public object Get(int fieldPos)
        {
            var name = writerSchema.Fields[fieldPos].Name;
            var currentField = ((RecordSchema)record.Schema).Fields.Single(field => field.Name == name);
            return record.Get(currentField.Pos);
        }

        public void Put(int fieldPos, object fieldValue) =>
            throw new NotSupportedException("Test fixture only writes historical Avro records.");
    }

    [Theory]
    [InlineData("Auth", "Role")]
    [InlineData("Auth", "UserSearch")]
    [InlineData("Post", "PostSearch")]
    [InlineData("Post", "CommentSearch")]
    [InlineData("Post", "PostViewSearch")]
    [InlineData("Post", "CategorySearch")]
    [InlineData("Post", "TagSearch")]
    [InlineData("Post", "SeriesSearch")]
    [InlineData("Post", "ShortLinkClick")]
    [InlineData("Post", "ShortLinkSearch")]
    [InlineData("Media", "MediaFileSearch")]
    [InlineData("Notification", "NewsletterSubscription")]
    [InlineData("Notification", "TelegramSubscription")]
    [InlineData("Jobs", "BroadcastJob")]
    public void contracts_record_uses_exact_canonical_wire_schema(string service, string recordName)
    {
        var file = recordName switch
        {
            "UserSearch" => "user_search.avsc",
            "PostSearch" => "post_search.avsc",
            "CommentSearch" => "comment_search.avsc",
            "PostViewSearch" => "post_view_search.avsc",
            "CategorySearch" => "category_search.avsc",
            "TagSearch" => "tag_search.avsc",
            "SeriesSearch" => "series_search.avsc",
            "ShortLinkClick" => "short_link_click.avsc",
            "ShortLinkSearch" => "short_link_search.avsc",
            "MediaFileSearch" => "media_file_search.avsc",
            "NewsletterSubscription" => "newsletter_subscription.avsc",
            "TelegramSubscription" => "telegram_subscription.avsc",
            "BroadcastJob" => "broadcast_job.avsc",
            _ => "role.avsc"
        };
        var sourceFile = Path.Combine(Root, "src", "Contracts", "Avro", "Schemas", service, file);
        var sourceSchema = Schema.Parse(File.ReadAllText(sourceFile));
        var contractType = typeof(Role).Assembly.GetType(
            $"{service}.Infrastructure.Sinks.Avro.{recordName}", throwOnError: true)!;

        var generatedSchema = Assert.IsAssignableFrom<Schema>(
            contractType.GetField("_SCHEMA")!.GetValue(null));

        Assert.Equal(sourceSchema.Fullname, generatedSchema.Fullname);
        Assert.Equal(sourceSchema.ToString(), generatedSchema.ToString());
    }

    [Fact]
    public void avro_contracts_have_one_canonical_source()
    {
        var schemaRoot = Path.Combine(Root, "src", "Contracts", "Avro", "Schemas");
        var generatedRoot = Path.Combine(Root, "src", "Contracts", "Avro", "Generated");

        Assert.Equal(14, Directory.GetFiles(schemaRoot, "*.avsc", SearchOption.AllDirectories).Length);
        Assert.Equal(36, Directory.GetFiles(generatedRoot, "*.cs", SearchOption.AllDirectories).Length);

        foreach (var service in new[] { "Auth", "Post", "Media", "Notification", "Jobs" })
        {
            Assert.False(Directory.Exists(Path.Combine(
                Root, "src", "Services", service, $"{service}.Infrastructure", "Sinks", "Avro")));
        }

        Assert.False(Directory.Exists(Path.Combine(
            Root, "src", "Services", "Reporting", "Reporting.Infrastructure", "Avro")));
    }

    private static string Root
    {
        get
        {
            for (var path = new DirectoryInfo(AppContext.BaseDirectory);
                 path is not null;
                 path = path.Parent)
            {
                if (File.Exists(Path.Combine(path.FullName, "App.slnx")))
                    return path.FullName;
            }

            throw new DirectoryNotFoundException("Cannot locate App.slnx for Avro contract test.");
        }
    }
}
