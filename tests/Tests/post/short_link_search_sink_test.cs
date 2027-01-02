using System.Reflection;
using Avro;
using Avro.Generic;
using Confluent.Kafka;
using Contracts.Common;
using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Post.Domain.Entities;
using Post.Infrastructure.Persistence;
using Post.Infrastructure.Sinks;
using Post.Infrastructure.Sinks.Avro;

namespace Tests;

[Collection("post_api")]
public sealed class short_link_search_sink_test(host_post host)
{
    [Fact]
    public async Task a_document_describes_the_link_and_its_target()
    {
        var post = await AddAsync(NewPost());
        var expires = DateTime.UtcNow.AddDays(1);
        var link = await AddAsync(NewLink("post", post.Id, item =>
        {
            (item.Note, item.UtmSource, item.UtmMedium, item.UtmCampaign) = ("ghi chú", "zalo", "chat", "Tết");
            (item.PasswordHash, item.ExpiresAt, item.ClickCount, item.CreatedBy) = ("secret-hash", expires, 12, 7);
        }));

        var (key, document) = Assert.Single(await AggregateAsync(
            new ShortLinkCdcEvent { LinkId = link.Id, ActionType = ShortLinkActionType.Create }));

        Assert.Equal((link.Id, link.Id, link.Code), (key.Id, document!.Id, document.Code));
        Assert.Equal(("post", post.Id, null, post.Title, post.Slug),
            (document.TargetType, document.TargetId, document.TargetUrl, document.TargetLabel, document.TargetSlug));
        Assert.Equal(("ghi chú", "zalo", "chat", "Tết"),
            (document.Note, document.UtmSource, document.UtmMedium, document.UtmCampaign));
        Assert.Equal((true, true, false, 12L, 7L),
            (document.HasPassword, document.IsActive, document.IsShared, document.ClickCount, document.CreatedBy));
        Assert.Equal(expires, new DateTime(document.ExpiresAt!.Value), TimeSpan.FromMilliseconds(1));
        Assert.Equal(ShortLinkActionType.Create, document.ActionType);
        Assert.DoesNotContain("PasswordHash", document.Schema.ToString());
    }

    [Fact]
    public async Task a_change_of_a_post_or_an_author_updates_the_links_to_it()
    {
        var post = await AddAsync(NewPost());
        var authorId = Random.Shared.NextInt64(1_000_000, long.MaxValue);
        var toPost = await AddAsync(NewLink("post", post.Id));
        var toAuthor = await AddAsync(NewLink("author", authorId));
        // The ids of posts and authors overlap, so these must stay out.
        await AddAsync(NewLink("author", post.Id));
        await AddAsync(NewLink("post", authorId));
        await EditAsync<PostEntity>(post.Id, item => (item.Title, item.DeletedAt) = ("Tên mới", DateTime.UtcNow));

        var documents = (await AggregateAsync(
                new ShortLinkCdcEvent { PostId = post.Id },
                new ShortLinkCdcEvent { AuthorId = authorId },
                new ShortLinkCdcEvent { PostId = long.MaxValue }))
            .ToDictionary(item => item.Key.Id, item => item.Value);

        Assert.Equal(new[] { toPost.Id, toAuthor.Id }.Order(), documents.Keys.Order());
        Assert.Equal("Tên mới", documents[toPost.Id]!.TargetLabel);
        Assert.Equal($"User {authorId}", documents[toAuthor.Id]!.TargetLabel);
    }

    [Fact]
    public async Task a_new_name_of_an_author_is_seen_by_a_worker_that_is_already_running()
    {
        var authorId = Random.Shared.NextInt64(1_000_000, long.MaxValue);
        await AddAsync(NewLink("author", authorId));
        var auth = new Dictionary<long, string> { [authorId] = "Tên cũ" };
        await using var services = new ServiceCollection()
            .AddScoped<IExportRelationResolver>(_ => new RememberingNames(auth)).BuildServiceProvider();
        await using var scope = host.Host.Services.CreateAsyncScope();
        var worker = new ShortLinkSearchService(
            scope.ServiceProvider.GetRequiredService<PostDbContext>(),
            scope.ServiceProvider.GetRequiredService<IElasticsearchClient>(),
            scope.ServiceProvider.GetRequiredService<IConfiguration>(),
            services.GetRequiredService<IServiceScopeFactory>());

        async Task<string?> Label() =>
            Assert.Single(await worker.GetAggregateDataAsync(new ShortLinkCdcEvent { AuthorId = authorId })).Value!.TargetLabel;

        Assert.Equal("Tên cũ", await Label());
        auth[authorId] = "Tên mới";
        Assert.Equal("Tên mới", await Label());
        auth[authorId] = "";
        Assert.Null(await Label());
    }

    [Fact]
    public async Task deleted_links_leave_the_index()
    {
        var kept = await AddAsync(NewLink("url", null));
        var deleted = await AddAsync(NewLink("url", null));
        await using var scope = host.Host.Services.CreateAsyncScope();
        var search = scope.ServiceProvider.GetRequiredService<IShortLinkSearchService>();
        var both = new[] { kept, deleted }.Select(link => new ShortLinkCdcEvent { LinkId = link.Id }).ToArray();

        async Task<IEnumerable<long>> Indexed()
        {
            await search.IndexToElsAsync(await search.GetAggregateDataAsync(both));
            await search.RefreshAsync();
            return (await search.SearchAsync(new { query = ElasticsearchQuery.Ids([kept.Id, deleted.Id]) })).Ids.Order();
        }

        Assert.Equal(new[] { kept.Id, deleted.Id }, await Indexed());
        await EditAsync<ShortLinkEntity>(deleted.Id, link => link.DeletedAt = DateTime.UtcNow);
        Assert.Equal([kept.Id], await Indexed());
    }

    [Fact]
    public async Task the_first_load_goes_through_every_link_once()
    {
        var links = new List<ShortLinkEntity>();
        for (var index = 0; index < 5; index++) links.Add(await AddAsync(NewLink("url", null)));
        await EditAsync<ShortLinkEntity>(links[2].Id, link => link.DeletedAt = DateTime.UtcNow);
        await using var scope = host.Host.Services.CreateAsyncScope();
        var search = scope.ServiceProvider.GetRequiredService<IShortLinkSearchService>();

        var loaded = new List<(EntityKey Key, ShortLinkSearch? Value)>();
        long? since = links[4].Id + 1;
        while (loaded.Count < 5)
        {
            var batch = (await search.GetAggregateDataAsync(since, 2)).ToArray();
            Assert.NotEmpty(batch);
            loaded.AddRange(batch);
            since = batch.Min(item => item.Key.Id);
        }

        var ids = links.Select(link => link.Id).ToHashSet();
        var ours = loaded.Where(item => ids.Contains(item.Key.Id)).ToArray();
        Assert.Equal(loaded.Count, loaded.Select(item => item.Key.Id).Distinct().Count());
        Assert.Null(ours.Single(item => item.Key.Id == links[2].Id).Value);
        Assert.All(ours.Where(item => item.Value != null),
            item => Assert.Equal(ShortLinkActionType.Init, item.Value!.ActionType));
    }

    private static readonly RecordSchema Envelope = (RecordSchema)Schema.Parse("""
        {
          "type": "record", "name": "Envelope", "fields": [
            { "name": "before", "type": ["null", { "type": "record", "name": "Row", "fields": [
              { "name": "id", "type": "long" },
              { "name": "display_name", "type": "string" },
              { "name": "username", "type": "string" },
              { "name": "is_active", "type": "boolean" },
              { "name": "last_login_at", "type": ["null", "long"] },
              { "name": "deleted_at", "type": ["null", "long"] }
            ] }] },
            { "name": "after", "type": ["null", "Row"] },
            { "name": "op", "type": "string" }
          ]
        }
        """);

    [Fact]
    public void links_and_their_targets_are_read_from_the_topics_of_the_database()
    {
        var created = Extract("cdc.post.public.short_links", "c", null, Row(5));
        var opened = Extract("cdc.post.public.short_links", "u", null, Row(5));
        var removed = Extract("cdc.post.public.short_links", "d", Row(5), null);
        var post = Extract("cdc.post.public.posts", "u", null, Row(6));

        Assert.Equal((5L, null, null, ShortLinkActionType.Create), Ids(created));
        Assert.Equal((5L, null, null, ShortLinkActionType.Update), Ids(opened));
        Assert.Equal((5L, null, null, ShortLinkActionType.Update), Ids(removed));
        Assert.Equal((null, 6L, null, ShortLinkActionType.Update), Ids(post));

        static (long?, long?, long?, ShortLinkActionType) Ids(ShortLinkCdcEvent[] events)
        {
            var item = Assert.Single(events);
            return (item.LinkId, item.PostId, item.AuthorId, item.ActionType);
        }
    }

    [Fact]
    public void only_a_change_of_the_name_of_an_author_matters()
    {
        const string topic = "cdc.auth.public.users";
        Assert.Empty(Extract(topic, "u", Row(7), Row(7, lastLogin: 1)));
        foreach (var after in new[] { Row(7, name: "Mới"), Row(7, username: "moi"), Row(7, isActive: false), Row(7, deleted: 1), null })
            Assert.Equal(7, Assert.Single(Extract(topic, "u", Row(7), after)).AuthorId);
        // Without the previous row nobody can tell what changed.
        Assert.Equal(7, Assert.Single(Extract(topic, "u", null, Row(7))).AuthorId);
    }

    private static ShortLinkCdcEvent[] Extract(string topic, string op, GenericRecord? before, GenericRecord? after)
    {
        var envelope = new GenericRecord(Envelope);
        envelope.Add("before", before);
        envelope.Add("after", after);
        envelope.Add("op", op);
        var extract = typeof(ShortLinkKafka).GetMethod("ExtractRecords", BindingFlags.Static | BindingFlags.NonPublic)!;
        ConsumeResult<GenericRecord, GenericRecord>[] data =
        [
            new() { Topic = topic, Message = new Message<GenericRecord, GenericRecord> { Value = envelope } }
        ];
        return [.. (IEnumerable<ShortLinkCdcEvent>)extract.Invoke(null, [data])!];
    }

    private static GenericRecord Row(long id, string name = "Tên", string username = "ten", bool isActive = true,
        long? lastLogin = null, long? deleted = null)
    {
        var row = new GenericRecord((RecordSchema)((UnionSchema)Envelope.Fields[0].Schema).Schemas[1]);
        row.Add("id", id);
        row.Add("display_name", name);
        row.Add("username", username);
        row.Add("is_active", isActive);
        row.Add("last_login_at", lastLogin);
        row.Add("deleted_at", deleted);
        return row;
    }

    private async Task<(EntityKey Key, ShortLinkSearch? Value)[]> AggregateAsync(params ShortLinkCdcEvent[] events)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        return [.. await scope.ServiceProvider.GetRequiredService<IShortLinkSearchService>().GetAggregateDataAsync(events)];
    }

    private async Task<T> AddAsync<T>(T entity) where T : class
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        db.Add(entity);
        await db.SaveChangesAsync();
        return entity;
    }

    private async Task EditAsync<T>(long id, Action<T> edit) where T : class
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        edit((await db.FindAsync<T>(id))!);
        await db.SaveChangesAsync();
    }

    private static PostEntity NewPost() => new()
    {
        AuthorId = 1, Title = "Tên cũ", Slug = $"sink-{Guid.NewGuid():N}", Content = "x", Status = "published",
        PublishedAt = DateTime.UtcNow.AddMinutes(-1), CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
    };

    private static ShortLinkEntity NewLink(string type, long? targetId, Action<ShortLinkEntity>? edit = null)
    {
        var link = new ShortLinkEntity
        {
            Code = $"sink-{Guid.NewGuid():N}", TargetType = type, TargetId = targetId,
            TargetUrl = type == "url" ? "https://example.com" : null, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
        };
        edit?.Invoke(link);
        return link;
    }

    /// <summary>Keeps every name it has looked up, as the real one does.</summary>
    private sealed class RememberingNames(Dictionary<long, string> auth) : IExportRelationResolver
    {
        private readonly Dictionary<long, string> known = [];

        public Task<IReadOnlyDictionary<long, string>> GetUserNamesAsync(
            IEnumerable<long> userIds, CancellationToken cancellationToken = default)
        {
            foreach (var id in userIds) known.TryAdd(id, auth[id]);
            return Task.FromResult<IReadOnlyDictionary<long, string>>(known);
        }

        public Task<IReadOnlyDictionary<long, string>> GetMediaNamesAsync(
            IEnumerable<long> mediaIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
