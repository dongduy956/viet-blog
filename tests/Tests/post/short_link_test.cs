using Contracts.Common;
using Contracts.Configurations;
using Contracts.Protos.Post;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Post.Application.Interfaces;
using Post.Application.Services;
using Post.Application.ShortLinks;
using Post.Domain.Entities;
using Post.Domain.Interfaces;
using Post.Infrastructure.Persistence;
using PostEntity = Post.Domain.Entities.PostEntity;

namespace Tests;

[Collection("post_api")]
public class short_link_test(host_post host)
{
    private static string Name(string prefix = "ten") => $"{prefix}-{Guid.NewGuid():N}"[..20];

    private static ShortLinkCreation Web(string? code = null) =>
        new() { Code = code ?? "", TargetType = "url", TargetUrl = "https://example.com/a" };

    [Fact]
    public async Task creates_a_link_with_every_option()
    {
        var code = Name();
        var expires = DateTime.UtcNow.AddDays(3);

        var link = await CreateAsync(new()
        {
            Code = code.ToUpperInvariant(), TargetType = "url", TargetUrl = " https://example.com/a ", Note = " Đối tác ",
            UtmSource = "facebook", UtmMedium = "social", UtmCampaign = "Tết 2027", Password = "123456",
            ExpiresAt = expires.ToString("O"), IsActive = false
        });

        Assert.Equal(code, link.Code);
        Assert.EndsWith($"/s/{code}", link.ShortUrl);
        Assert.Equal("https://example.com/a", link.TargetUrl);
        Assert.Equal("https://example.com/a", link.TargetLabel);
        Assert.Equal(("Đối tác", "facebook", "social", "Tết 2027"), (link.Note, link.UtmSource, link.UtmMedium, link.UtmCampaign));
        Assert.Equal((true, false, "disabled"), (link.HasPassword, link.IsActive, link.Status));
        Assert.Equal(expires, DateTime.Parse(link.ExpiresAt).ToUniversalTime(), TimeSpan.FromMilliseconds(1));
        Assert.Equal("User 7", link.CreatedByName);
        Assert.DoesNotContain("123456", link.ToString());
    }

    [Fact]
    public async Task looks_up_the_code_immediately_and_ignores_a_deleted_link()
    {
        var link = await CreateAsync(Web());
        var lookup = new ShortLinkLookup { Code = link.Code.ToUpperInvariant() };
        Assert.Equal(link.Id, (await RunAsync(service => service.GetAsync(lookup))).ShouldSucceed().Link.Id);
        await DeleteAsync(link.Id);
        Assert.Equal(404, (await RunAsync(service => service.GetAsync(lookup))).Errors.Single().StatusCode);
    }

    [Fact]
    public async Task creates_a_code_when_none_is_given()
    {
        var link = await CreateAsync(Web());
        Assert.Equal(7, link.Code.Length);
        Assert.Equal((true, "active", false), (link.IsActive, link.Status, link.HasPassword));
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("-abc")]
    [InlineData("tết-2027")]
    [InlineData("a/b/c")]
    public async Task refuses_an_invalid_name(string code) =>
        Assert.Equal("code", (await TryCreateAsync(Web(code))).Errors.Single().Target);

    [Fact]
    public async Task a_name_is_given_out_once_even_after_deletion()
    {
        var code = Name();
        var link = await CreateAsync(Web(code));
        var taken = Assert.Single((await TryCreateAsync(Web(code.ToUpperInvariant()))).Errors);
        Assert.Equal((409, "code"), (taken.StatusCode, taken.Target));

        await DeleteAsync(link.Id);

        Assert.Equal(409, Assert.Single((await TryCreateAsync(Web(code))).Errors).StatusCode);
    }

    [Fact]
    public async Task only_one_of_two_simultaneous_requests_gets_a_name()
    {
        var code = Name();

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => TryCreateAsync(Web(code))));

        Assert.Single(results, result => result.IsSuccess);
        Assert.All(results.Where(result => !result.IsSuccess), result => Assert.Equal(409, result.Errors.Single().StatusCode));
    }

    public static TheoryData<string, Action<ShortLinkCreation>> Invalid => new()
    {
        { "target_type", request => request.TargetType = "" },
        { "target_type", request => request.TargetType = "page" },
        { "target_url", request => request.TargetUrl = "javascript:alert(1)" },
        { "target_url", request => request.TargetUrl = "http://192.168.1.1" },
        { "target_id", request => request.TargetType = "post" },
        { "target_id", request => (request.TargetType, request.TargetId) = ("post", long.MaxValue) },
        { "target_id", request => (request.TargetType, request.TargetId) = ("author", -1) },
        { "note", request => request.Note = new string('x', 501) },
        { "utm_source", request => request.UtmSource = new string('x', 101) },
        { "password", request => request.Password = "12345" },
        { "password", request => request.Password = new string('x', 101) },
        { "expires_at", request => request.ExpiresAt = "ngày mai" },
        { "expires_at", request => request.ExpiresAt = DateTime.UtcNow.AddMinutes(-1).ToString("O") }
    };

    [Theory]
    [MemberData(nameof(Invalid))]
    public async Task refuses_invalid_values(string field, Action<ShortLinkCreation> change)
    {
        var request = Web();
        change(request);
        var error = Assert.Single((await TryCreateAsync(request)).Errors);
        Assert.Equal((400, field), (error.StatusCode, error.Target));
    }

    [Fact]
    public async Task a_draft_cannot_be_linked()
    {
        var draft = await AddPostAsync("Nháp", "draft");
        var error = Assert.Single((await TryCreateAsync(new() { TargetType = "post", TargetId = draft.Id })).Errors);
        Assert.Equal("target_id", error.Target);
        Assert.DoesNotContain("Nháp", error.Message);
    }

    [Fact]
    public async Task update_changes_only_what_is_sent()
    {
        var link = await CreateAsync(new()
        {
            TargetType = "url", TargetUrl = "https://example.com/a", Note = "cũ", UtmSource = "zalo", Password = "123456",
            ExpiresAt = DateTime.UtcNow.Date.AddDays(2).ToString("O")
        });

        var paused = await UpdateAsync(new() { Id = link.Id, IsActive = false });
        Assert.Equal(("cũ", "zalo", true, link.ExpiresAt, "https://example.com/a", false),
            (paused.Note, paused.UtmSource, paused.HasPassword, paused.ExpiresAt, paused.TargetUrl, paused.IsActive));

        var cleared = await UpdateAsync(new() { Id = link.Id, Note = "", UtmSource = "", Password = "", ExpiresAt = "", IsActive = true });
        Assert.Equal(("", "", false, "", true, "active"),
            (cleared.Note, cleared.UtmSource, cleared.HasPassword, cleared.ExpiresAt, cleared.IsActive, cleared.Status));

        var post = await AddPostAsync("Bài đích");
        var moved = await UpdateAsync(new() { Id = link.Id, TargetType = "post", TargetId = post.Id });
        Assert.Equal(("post", post.Id, "Bài đích", $"/posts/{post.Slug}", link.Code),
            (moved.TargetType, moved.TargetId, moved.TargetLabel, moved.TargetUrl, moved.Code));
    }

    [Fact]
    public async Task an_expired_link_can_be_edited_without_a_new_date()
    {
        var link = await CreateAsync(Web());
        await EditRowAsync(link.Id, "expires_at = now() - interval '1 day'");

        var updated = await UpdateAsync(new() { Id = link.Id, Note = "đã hết hạn" });

        Assert.Equal("expired", updated.Status);
    }

    [Fact]
    public async Task editing_does_not_undo_visits_that_happen_meanwhile()
    {
        var link = await CreateAsync(Web());
        await using var scope = host.Host.Services.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IPostUnitOfWork>();
        // The edit has read the link already when somebody opens it.
        await uow.ShortLinks.Query().SingleAsync(item => item.Id == link.Id);
        await OpenAsync(link.Code);

        (await scope.ServiceProvider.GetRequiredService<IShortLinkService>()
            .UpdateAsync(new() { Id = link.Id, Note = "sửa" })).ShouldSucceed();

        Assert.Equal(1, (await GetAsync(link.Id)).ClickCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task a_saved_link_is_returned_even_when_its_names_cannot_be_looked_up(bool hangs)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = ActivatorUtilities.CreateInstance<ShortLinkService>(scope.ServiceProvider, new MissingNames(hangs));
        var code = Name();

        var created = (await service.CreateAsync(Web(code), 7).WaitAsync(TimeSpan.FromSeconds(10))).ShouldSucceed().Link;
        var updated = (await service.UpdateAsync(new() { Id = created.Id, Note = "sửa" }).WaitAsync(TimeSpan.FromSeconds(10)))
            .ShouldSucceed().Link;

        Assert.Equal((code, "", "sửa"), (created.Code, created.CreatedByName, updated.Note));
    }

    [Fact]
    public async Task a_shared_link_only_changes_its_note_and_state()
    {
        var post = await AddPostAsync("Chia sẻ");
        var link = await ShareAsync(post.Id);
        Assert.True(link.IsShared);
        Assert.Empty(link.CreatedByName);

        Assert.Equal("ghi chú", (await UpdateAsync(new() { Id = link.Id, Note = "ghi chú", IsActive = false })).Note);
        foreach (var request in new ShortLinkUpdate[]
        {
            new() { Id = link.Id, Password = "123456" }, new() { Id = link.Id, UtmSource = "x" }, new() { Id = link.Id, ExpiresAt = "" },
            new() { Id = link.Id, TargetType = "url", TargetUrl = "https://example.com" }
        })
            Assert.Equal("shared_link_locked", Assert.Single((await TryUpdateAsync(request)).Errors).Code);
    }

    [Fact]
    public async Task missing_links_are_reported()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IShortLinkService>();

        Assert.Equal(404, (await service.GetAsync(new() { Id = 999999 })).Errors.Single().StatusCode);
        Assert.Equal(404, (await service.UpdateAsync(new() { Id = 999999 })).Errors.Single().StatusCode);
        Assert.Equal(404, (await service.DeleteAsync(new() { Id = 999999 })).Errors.Single().StatusCode);
        Assert.Equal(404, (await service.GetStatsAsync(new() { Id = 999999 })).Errors.Single().StatusCode);
    }

    [Fact]
    public async Task deletes_several_links()
    {
        var first = await CreateAsync(Web());
        var second = await CreateAsync(Web());
        await using var scope = host.Host.Services.CreateAsyncScope();
        var request = new BatchDeletion { Ids = { first.Id, second.Id, 999999 } };

        var result = (await scope.ServiceProvider.GetRequiredService<IShortLinkService>().DeleteManyAsync(request)).ShouldSucceed();

        Assert.Equal(2, result.DeletedCount);
    }

    [Fact]
    public async Task filters_and_searches()
    {
        var mark = Guid.NewGuid().ToString("N")[..10];
        var post = await AddPostAsync($"Bài {mark} 100%_\\");
        var web = await CreateAsync(new() { TargetType = "url", TargetUrl = $"https://example.com/{mark}" });
        var locked = await CreateAsync(new() { TargetType = "url", TargetUrl = "https://example.com", Note = $"Ghi chú {mark}", Password = "123456" });
        var byPost = await CreateAsync(new() { TargetType = "post", TargetId = post.Id });
        var byCode = await CreateAsync(Web($"m-{mark}"));
        var shared = await ShareAsync(post.Id);
        await UpdateAsync(new() { Id = web.Id, IsActive = false });
        await EditRowAsync(byCode.Id, "expires_at = now() - interval '1 day'");

        async Task Expect(ShortLinkParams filter, params ShortLinkRecord[] expected)
        {
            if (filter.Search.Length == 0) filter.Search = mark;
            Assert.Equal(expected.Select(link => link.Id).Order(), (await ListAsync(filter)).Links.Select(link => link.Id).Order());
        }

        await Expect(new(), web, locked, byPost, byCode, shared);
        await Expect(new() { Search = mark.ToUpperInvariant() }, web, locked, byPost, byCode, shared);
        await Expect(new() { Search = $"{mark} 100%_\\" }, byPost, shared);
        await Expect(new() { Status = "active" }, locked, byPost, shared);
        await Expect(new() { Status = "disabled" }, web);
        await Expect(new() { Status = "expired" }, byCode);
        await Expect(new() { TargetType = "post" }, byPost, shared);
        await Expect(new() { HasPassword = true }, locked);
        await Expect(new() { HasPassword = false }, web, byPost, byCode, shared);
        await Expect(new() { Origin = "share" }, shared);
        await Expect(new() { Origin = "admin", TargetType = "post" }, byPost);
        await Expect(new() { Search = "khong-co-gi-ca" });
    }

    [Fact]
    public async Task finds_links_by_the_address_or_the_author_of_their_target()
    {
        var post = await AddPostAsync("Tiêu đề không nhắc tới địa chỉ");
        var toPost = await CreateAsync(new() { TargetType = "post", TargetId = post.Id });
        // Names are "User <id>" here, so the first name also begins the second one.
        var id = Random.Shared.NextInt64(10_000_000, 99_999_999);
        var toAuthor = await CreateAsync(new() { TargetType = "author", TargetId = id });
        var toOther = await CreateAsync(new() { TargetType = "author", TargetId = id * 10 });

        async Task<IEnumerable<long>> Find(string search) =>
            (await ListAsync(new() { Search = search, Limit = 100 })).Links.Select(link => link.Id).Order();
        async Task Expect(string search, params ShortLinkRecord[] expected) =>
            Assert.Equal(expected.Select(link => link.Id).Order(), await Find(search));

        await Expect(post.Slug, toPost);
        // Otherwise searching for "post" would list every link to a post.
        Assert.DoesNotContain(toPost.Id, await Find("/posts/"));
        await Expect($"/authors/{id}", toAuthor);
        await Expect($"user {id}", toAuthor, toOther);
        await Expect($"/authors/{id}x");
    }

    [Theory]
    [InlineData("newest")]
    [InlineData("clicks")]
    public async Task pages_forwards_and_backwards(string sort)
    {
        var mark = Guid.NewGuid().ToString("N")[..10];
        var links = new List<ShortLinkRecord>();
        for (var index = 0; index < 5; index++) links.Add(await CreateAsync(Web($"{mark}-{index}")));
        // Two links share a count, so the order also depends on the id.
        for (var index = 0; index < 5; index++) await EditRowAsync(links[index].Id, $"click_count = {(index + 1) / 2}");
        var expected = links.Select(link => link.Id).Reverse().ToArray();
        ShortLinkParams Page(string before = "", string after = "") =>
            new() { Search = mark, Sort = sort, Limit = 2, Before = before, After = after };

        var first = await ListAsync(Page());
        var second = await ListAsync(Page(after: first.After));
        var third = await ListAsync(Page(after: second.After));
        var back = await ListAsync(Page(before: third.Before));

        Assert.Equal(expected, first.Links.Concat(second.Links).Concat(third.Links).Select(link => link.Id));
        Assert.Equal(("", ""), (first.Before, third.After));
        Assert.Equal(second.Links.Select(link => link.Id), back.Links.Select(link => link.Id));
        Assert.Equal(first.Links.Select(link => link.Id),
            (await ListAsync(Page(before: back.Before))).Links.Select(link => link.Id));
    }

    [Fact]
    public async Task a_filtered_list_comes_from_the_index_and_the_full_list_from_the_database()
    {
        var link = await CreateAsync(Web());
        var filter = new ShortLinkParams { Search = link.Code };

        Assert.Empty((await ListWithoutIndexingAsync(filter)).Links);
        Assert.Equal(link.Id, (await ListWithoutIndexingAsync(new())).Links[0].Id);
        Assert.Equal(link.Id, Assert.Single((await ListAsync(filter)).Links).Id);

        await DeleteAsync(link.Id);
        Assert.Empty((await ListWithoutIndexingAsync(filter)).Links);
        Assert.Empty((await ListAsync(filter)).Links);
    }

    [Fact]
    public async Task finds_words_typed_without_accents()
    {
        var mark = Guid.NewGuid().ToString("N")[..10];
        var post = await AddPostAsync($"Đường về Huế {mark}");
        var toPost = await CreateAsync(new() { TargetType = "post", TargetId = post.Id });
        var noted = await CreateAsync(new() { TargetType = "url", TargetUrl = "https://example.com", Note = $"Đối tác Huế {mark}" });

        async Task Expect(string search, ShortLinkRecord expected) =>
            Assert.Equal(expected.Id, Assert.Single((await ListAsync(new() { Search = search })).Links).Id);

        await Expect($"duong ve hue {mark[..6]}", toPost);
        await Expect($"{mark} doi tac", noted);
    }

    [Theory]
    [InlineData("newest")]
    [InlineData("clicks")]
    public async Task changes_since_the_last_indexing_do_not_lose_a_page(string sort)
    {
        var mark = Guid.NewGuid().ToString("N")[..10];
        var links = new List<ShortLinkRecord>();
        for (var index = 0; index < 5; index++) links.Add(await CreateAsync(Web($"{mark}-{index}")));
        for (var index = 0; index < 5; index++) await EditRowAsync(links[index].Id, $"click_count = {index}");
        await host.IndexShortLinksAsync();
        for (var index = 0; index < 5; index++) await EditRowAsync(links[index].Id, $"click_count = {50 - index}");
        await DeleteAsync(links[3].Id);

        var seen = new List<long>();
        var after = "";
        do
        {
            var page = await ListWithoutIndexingAsync(new() { Search = mark, Sort = sort, Limit = 2, After = after });
            seen.AddRange(page.Links.Select(link => link.Id));
            after = page.After;
        } while (after.Length > 0);

        Assert.Equal(new[] { 4, 2, 1, 0 }.Select(index => links[index].Id), seen);
    }

    [Fact]
    public async Task a_long_address_finds_its_link()
    {
        var address = $"https://example.com/{Guid.NewGuid():N}?{new string('a', 1500)}";
        var link = await CreateAsync(new() { TargetType = "url", TargetUrl = address });
        await CreateAsync(new() { TargetType = "url", TargetUrl = address[..^1] + "b" });
        Assert.Equal(link.Id, Assert.Single((await ListAsync(new() { Search = address })).Links).Id);
    }

    [Theory]
    [InlineData("x", 2048)]
    [InlineData("x ", 1024)]
    [InlineData("x", 20_000)]
    public async Task a_very_long_search_finds_nothing(string text, int times) =>
        Assert.Empty((await ListAsync(new() { Search = string.Concat(Enumerable.Repeat(text, times)) })).Links);

    [Fact]
    public async Task exports_every_page_to_a_known_service_only()
    {
        var mark = Guid.NewGuid().ToString("N")[..10];
        for (var index = 0; index < 101; index++) await CreateAsync(Web($"{mark}-{index}"));

        Assert.Equal(101, (await ExportAsync(mark)).Select(link => link.Code).Distinct().Count());
        Assert.Equal(401, Assert.Single(await ExportAsync(mark, [])).Result.StatusCode);
    }

    [Fact]
    public async Task exported_addresses_are_complete()
    {
        var site = host.Host.Services.GetRequiredService<IOptions<ShortLinkOptions>>().Value.PublicUrl;
        Assert.StartsWith("http", site);
        var post = await AddPostAsync("Xuất");
        var toPost = await CreateAsync(new() { TargetType = "post", TargetId = post.Id });
        var toWeb = await CreateAsync(Web());

        var exported = Assert.Single(await ExportAsync(toPost.Code));

        Assert.Equal(($"{site}/s/{toPost.Code}", $"{site}/posts/{post.Slug}"), (exported.ShortUrl, exported.TargetUrl));
        Assert.Equal("https://example.com/a", Assert.Single(await ExportAsync(toWeb.Code)).TargetUrl);
    }

    [Fact]
    public async Task refuses_unknown_filters_and_cursors()
    {
        await CreateAsync(Web());
        await CreateAsync(Web());
        var newest = (await ListAsync(new() { Limit = 1 })).After;
        foreach (var filter in new ShortLinkParams[]
        {
            new() { Status = "x" }, new() { TargetType = "x" }, new() { Origin = "x" }, new() { Sort = "x" },
            new() { After = "x" }, new() { Before = "!!" }, new() { Before = "a", After = "b" }, new() { Sort = "clicks", After = newest }
        })
        {
            await using var scope = host.Host.Services.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<IShortLinkService>().ListAsync(filter);
            Assert.Equal(400, Assert.Single(result.Errors).StatusCode);
        }
    }

    [Fact]
    public async Task statistics_cover_every_day_of_the_period()
    {
        var link = await CreateAsync(Web());
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        await using (var scope = host.Host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
            db.ShortLinkClicks.AddRange(
                new ShortLinkClickEntity { LinkId = link.Id, Day = today, Source = "zalo", Device = "mobile", Clicks = 2 },
                new ShortLinkClickEntity { LinkId = link.Id, Day = today.AddDays(-6), Source = "facebook", Device = "mobile", Clicks = 5 },
                new ShortLinkClickEntity { LinkId = link.Id, Day = today.AddDays(-7), Source = "direct", Device = "desktop", Clicks = 9 });
            await db.SaveChangesAsync();
        }

        var week = await StatsAsync(link.Id, 7);
        Assert.Equal(7, week.Activity.Count);
        Assert.Equal(today.AddDays(-6).ToString("yyyy-MM-dd"), week.Activity[0].Date);
        Assert.Equal([5L, 0, 0, 0, 0, 0, 2], week.Activity.Select(day => day.Clicks));
        Assert.Equal(7, week.PeriodClicks);
        Assert.Equal(["facebook", "zalo"], week.Sources.Select(source => source.Name));
        Assert.Equal(("mobile", 7L), (week.Devices.Single().Name, week.Devices.Single().Clicks));

        Assert.Equal((30, 16L), ((await StatsAsync(link.Id, 30)).Activity.Count, (await StatsAsync(link.Id, 30)).PeriodClicks));
        Assert.Equal(30, (await StatsAsync(link.Id, 12345)).Days);
    }

    private Task<Contracts.Results.ServiceResult<ShortLinkDetail>> TryCreateAsync(ShortLinkCreation request) =>
        RunAsync(service => service.CreateAsync(request, 7));

    private async Task<ShortLinkRecord> CreateAsync(ShortLinkCreation request) => (await TryCreateAsync(request)).ShouldSucceed().Link;

    private Task<Contracts.Results.ServiceResult<ShortLinkDetail>> TryUpdateAsync(ShortLinkUpdate request) =>
        RunAsync(service => service.UpdateAsync(request));

    private async Task<ShortLinkRecord> UpdateAsync(ShortLinkUpdate request) => (await TryUpdateAsync(request)).ShouldSucceed().Link;

    private async Task<ShortLinkRecord> GetAsync(long id) =>
        (await RunAsync(service => service.GetAsync(new() { Id = id }))).ShouldSucceed().Link;

    private async Task<ShortLinkCatalog> ListAsync(ShortLinkParams filter)
    {
        await host.IndexShortLinksAsync();
        return await ListWithoutIndexingAsync(filter);
    }

    private async Task<ShortLinkCatalog> ListWithoutIndexingAsync(ShortLinkParams filter) =>
        (await RunAsync(service => service.ListAsync(filter))).ShouldSucceed();

    private async Task<ShortLinkStats> StatsAsync(long id, int days) =>
        (await RunAsync(service => service.GetStatsAsync(new() { Id = id, Days = days }))).ShouldSucceed();

    private async Task DeleteAsync(long id) =>
        (await RunAsync(service => service.DeleteAsync(new() { Id = id }))).ShouldSucceed();

    private async Task<TResult> RunAsync<TResult>(Func<IShortLinkService, Task<TResult>> run)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        return await run(scope.ServiceProvider.GetRequiredService<IShortLinkService>());
    }

    private async Task<List<ShortLinkRecord>> ExportAsync(string search, Metadata? headers = null)
    {
        await host.IndexShortLinksAsync();
        using var channel = GrpcChannel.ForAddress("http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        using var call = new ShortLinkExportGrpcService.ShortLinkExportGrpcServiceClient(channel).StreamShortLinks(
            new ShortLinkParams { Search = search, Sort = "clicks" },
            headers ?? new Metadata { { ExportSourceOptions.KeyHeader, TestSecurityConfiguration.ExportServiceKey } });
        return await call.ResponseStream.ReadAllAsync().ToListAsync();
    }

    private async Task<ShortLinkRecord> ShareAsync(long postId)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var code = (await scope.ServiceProvider.GetRequiredService<IShortLinkVisitService>()
            .ShareAsync(new() { PostId = postId })).ShouldSucceed().Code;
        return Assert.Single((await ListAsync(new() { Search = code })).Links);
    }

    private async Task OpenAsync(string code)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<IShortLinkVisitService>()
            .OpenAsync(new() { Code = code, UserAgent = "Mozilla/5.0 (Windows NT 10.0)" })).ShouldSucceed();
    }

    private async Task EditRowAsync(long id, string set)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var sql = $"UPDATE short_links SET {set} WHERE id = {id}";
        await scope.ServiceProvider.GetRequiredService<PostDbContext>().Database.ExecuteSqlRawAsync(sql);
    }

    private async Task<PostEntity> AddPostAsync(string title, string status = "published")
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var post = new PostEntity
        {
            AuthorId = 1, Title = title, Slug = $"short-{Guid.NewGuid():N}", Content = "x", Status = status,
            PublishedAt = DateTime.UtcNow.AddMinutes(-1), CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
        };
        db.Posts.Add(post);
        await db.SaveChangesAsync();
        return post;
    }

    private sealed class MissingNames(bool hangs) : IExportRelationResolver
    {
        public async Task<IReadOnlyDictionary<long, string>> GetUserNamesAsync(
            IEnumerable<long> userIds, CancellationToken cancellationToken = default)
        {
            if (hangs) await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("Auth is away.");
        }

        public Task<IReadOnlyDictionary<long, string>> GetMediaNamesAsync(
            IEnumerable<long> mediaIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
