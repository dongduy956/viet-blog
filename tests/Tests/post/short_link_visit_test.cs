using System.Text;
using Contracts.Protos.Post;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Post.Application.Interfaces;
using Post.Infrastructure.Persistence;
using PostEntity = Post.Domain.Entities.PostEntity;

namespace Tests;

[Collection("post_api")]
public class short_link_visit_test(host_post host)
{
    private const string Browser = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/140";

    [Fact]
    public async Task opens_a_web_address_and_counts_the_visit()
    {
        var link = await CreateAsync(new() { TargetType = "url", TargetUrl = "https://example.com/a", UtmSource = "zalo" });

        var outcome = await OpenAsync(link.Code.ToUpperInvariant(), "https://l.facebook.com/");

        Assert.Equal("redirect", outcome.State);
        Assert.Equal("https://example.com/a?utm_source=zalo", outcome.Url);
        var stats = await StatsAsync(link.Id);
        Assert.Equal(1, stats.PeriodClicks);
        Assert.Equal(1, stats.Link.ClickCount);
        Assert.NotEmpty(stats.Link.LastClickedAt);
        Assert.Equal(("facebook", 1), (Assert.Single(stats.Sources).Name, stats.Sources[0].Clicks));
        Assert.Equal("desktop", Assert.Single(stats.Devices).Name);
    }

    [Fact]
    public async Task follows_a_post_after_its_slug_changes()
    {
        var post = await AddPostAsync();
        var link = await CreateAsync(new() { TargetType = "post", TargetId = post.Id });
        Assert.Equal($"/posts/{post.Slug}", (await OpenAsync(link.Code)).Url);

        await ChangePostAsync(post.Id, item => item.Slug = post.Slug + "-moi");

        Assert.Equal($"/posts/{post.Slug}-moi", (await OpenAsync(link.Code)).Url);
    }

    [Fact]
    public async Task opens_an_author()
    {
        var link = await CreateAsync(new() { TargetType = "author", TargetId = 42 });
        Assert.Equal("/authors/42", (await OpenAsync(link.Code)).Url);
    }

    [Fact]
    public async Task closed_links_say_why_and_never_reveal_the_target()
    {
        var disabled = await CreateAsync(Web());
        var expired = await CreateAsync(Web());
        var deleted = await CreateAsync(Web());
        await UpdateAsync(new() { Id = disabled.Id, IsActive = false });
        await EditRowAsync(expired.Id, "expires_at = now() - interval '1 second'");
        await WithServiceAsync<IShortLinkService, DeleteShortLinkResult>(async service =>
            (await service.DeleteAsync(new ShortLinkLookup { Id = deleted.Id })).ShouldSucceed());

        foreach (var (code, state) in new[]
        {
            (disabled.Code, "disabled"), (expired.Code, "expired"), (deleted.Code, "not_found"),
            ("khong-co", "not_found"), ("", "not_found"), (new string('x', 5000), "not_found"), ("a\0b", "not_found")
        })
        {
            var outcome = await OpenAsync(code);
            Assert.Equal(state, outcome.State);
            Assert.Empty(outcome.Url);
        }
    }

    [Theory]
    [InlineData("draft")]
    [InlineData("archived")]
    [InlineData("deleted")]
    [InlineData("future")]
    public async Task a_post_that_is_no_longer_public_is_unavailable(string change)
    {
        var post = await AddPostAsync();
        var link = await CreateAsync(new() { TargetType = "post", TargetId = post.Id });

        await ChangePostAsync(post.Id, item =>
        {
            if (change == "deleted") item.DeletedAt = DateTime.UtcNow;
            else if (change == "future") item.PublishedAt = DateTime.UtcNow.AddDays(1);
            else item.Status = change;
        });

        var outcome = await OpenAsync(link.Code);
        Assert.Equal(("unavailable", ""), (outcome.State, outcome.Url));
    }

    [Fact]
    public async Task robots_and_prefetches_are_sent_on_but_not_counted()
    {
        var link = await CreateAsync(Web());

        Assert.Equal("redirect", (await OpenAsync(link.Code, userAgent: "facebookexternalhit/1.1")).State);
        Assert.Equal("redirect", (await OpenAsync(link.Code, userAgent: "")).State);
        Assert.Equal("redirect", (await OpenAsync(link.Code, skipCount: true)).State);

        Assert.Equal(0, (await StatsAsync(link.Id)).Link.ClickCount);
    }

    [Fact]
    public async Task simultaneous_visits_are_all_counted()
    {
        var link = await CreateAsync(Web());

        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => OpenAsync(link.Code)));

        var stats = await StatsAsync(link.Id);
        Assert.Equal((20, 20), (stats.Link.ClickCount, stats.PeriodClicks));
    }

    [Fact]
    public async Task a_password_hides_the_target_until_it_is_entered()
    {
        var link = await CreateAsync(new() { TargetType = "url", TargetUrl = "https://example.com/secret", Password = " mật khẩu " });

        var asked = await OpenAsync(link.Code);
        var wrong = await UnlockAsync(link.Code, "mật khẩu");
        Assert.Equal(("password", ""), (asked.State, asked.Url));
        Assert.Equal(("wrong_password", ""), (wrong.State, wrong.Url));
        Assert.Equal(0, (await StatsAsync(link.Id)).Link.ClickCount);

        var right = await UnlockAsync(link.Code, " mật khẩu ");
        Assert.Equal(("redirect", "https://example.com/secret"), (right.State, right.Url));
        Assert.Equal(1, (await StatsAsync(link.Id)).Link.ClickCount);
    }

    [Fact]
    public async Task an_accented_password_works_however_the_keyboard_composes_it()
    {
        var link = await CreateAsync(new()
        {
            TargetType = "url", TargetUrl = "https://example.com", Password = "Tết-2027".Normalize(NormalizationForm.FormC)
        });
        Assert.Equal("redirect", (await UnlockAsync(link.Code, "Tết-2027".Normalize(NormalizationForm.FormD))).State);

        await UpdateAsync(new() { Id = link.Id, Password = "Mật khẩu".Normalize(NormalizationForm.FormD) });
        Assert.Equal("redirect", (await UnlockAsync(link.Code, "Mật khẩu".Normalize(NormalizationForm.FormC))).State);
    }

    [Fact]
    public async Task closed_links_are_reported_before_the_password_is_checked()
    {
        var link = await CreateAsync(new() { TargetType = "url", TargetUrl = "https://example.com", Password = "123456" });
        await UpdateAsync(new() { Id = link.Id, IsActive = false });

        Assert.Equal("disabled", (await OpenAsync(link.Code)).State);
        Assert.Equal("disabled", (await UnlockAsync(link.Code, "123456")).State);
    }

    [Fact]
    public async Task unlocking_a_link_without_a_password_opens_it()
    {
        var link = await CreateAsync(Web());
        Assert.Equal("redirect", (await UnlockAsync(link.Code, "")).State);
    }

    [Fact]
    public async Task too_many_wrong_passwords_lock_the_link_for_a_while()
    {
        var link = await CreateAsync(new() { TargetType = "url", TargetUrl = "https://example.com", Password = "123456" });

        var outcomes = await Task.WhenAll(Enumerable.Range(0, 40).Select(number => UnlockAsync(link.Code, $"wrong-{number}")));

        Assert.Equal(20, outcomes.Count(outcome => outcome.State == "wrong_password"));
        Assert.Equal(20, outcomes.Count(outcome => outcome.State == "locked"));
        Assert.Equal("locked", (await UnlockAsync(link.Code, "123456")).State);

        await EditRowAsync(link.Id, "failed_unlocks_since = now() - interval '15 minutes'");
        Assert.Equal("redirect", (await UnlockAsync(link.Code, "123456")).State);
    }

    [Fact]
    public async Task correct_passwords_do_not_use_up_the_attempts()
    {
        var link = await CreateAsync(new() { TargetType = "url", TargetUrl = "https://example.com", Password = "123456" });

        for (var visit = 0; visit < 25; visit++)
            Assert.Equal("redirect", (await UnlockAsync(link.Code, "123456")).State);
        Assert.Equal("wrong_password", (await UnlockAsync(link.Code, "nope-nope")).State);
    }

    [Fact]
    public async Task a_new_password_clears_the_lock()
    {
        var link = await CreateAsync(new() { TargetType = "url", TargetUrl = "https://example.com", Password = "123456" });
        await EditRowAsync(link.Id, "failed_unlocks = 20, failed_unlocks_since = now()");
        Assert.Equal("locked", (await UnlockAsync(link.Code, "123456")).State);

        await UpdateAsync(new() { Id = link.Id, Password = "654321" });

        Assert.Equal("redirect", (await UnlockAsync(link.Code, "654321")).State);
    }

    [Fact]
    public async Task sharing_gives_every_reader_the_same_link()
    {
        var post = await AddPostAsync();

        var codes = await Task.WhenAll(Enumerable.Range(0, 10).Select(async _ =>
            (await ShareAsync(new() { PostId = post.Id })).ShouldSucceed().Code));

        var code = Assert.Single(codes.Distinct());
        Assert.Equal($"/posts/{post.Slug}", (await OpenAsync(code)).Url);
        var author = (await ShareAsync(new() { AuthorId = post.AuthorId })).ShouldSucceed().Code;
        Assert.Equal(author, (await ShareAsync(new() { AuthorId = post.AuthorId })).ShouldSucceed().Code);
        Assert.NotEqual(code, author);
    }

    [Fact]
    public async Task sharing_ignores_links_made_by_staff()
    {
        var post = await AddPostAsync();
        var campaign = await CreateAsync(new() { TargetType = "post", TargetId = post.Id, Password = "123456" });

        Assert.NotEqual(campaign.Code, (await ShareAsync(new() { PostId = post.Id })).ShouldSucceed().Code);
    }

    [Fact]
    public async Task only_public_content_can_be_shared()
    {
        var draft = await AddPostAsync(item => item.Status = "draft");

        foreach (var target in new ShareTarget[]
            { new(), new() { PostId = draft.Id }, new() { PostId = long.MaxValue }, new() { AuthorId = -1 }, new() { PostId = 1, AuthorId = 1 } })
            Assert.False((await ShareAsync(target)).IsSuccess);
    }

    [Fact]
    public async Task a_disabled_shared_link_is_not_handed_out_and_a_deleted_one_is_replaced()
    {
        var post = await AddPostAsync();
        var first = (await ShareAsync(new() { PostId = post.Id })).ShouldSucceed().Code;
        var link = await FindAsync(first);

        await UpdateAsync(new() { Id = link.Id, IsActive = false });
        Assert.False((await ShareAsync(new() { PostId = post.Id })).IsSuccess);

        await WithServiceAsync<IShortLinkService, DeleteShortLinkResult>(async service =>
            (await service.DeleteAsync(new ShortLinkLookup { Id = link.Id })).ShouldSucceed());
        Assert.NotEqual(first, (await ShareAsync(new() { PostId = post.Id })).ShouldSucceed().Code);
        Assert.Equal("not_found", (await OpenAsync(first)).State);
    }

    private static ShortLinkCreation Web() => new() { TargetType = "url", TargetUrl = "https://example.com" };

    private Task<ShortLinkRecord> CreateAsync(ShortLinkCreation request) =>
        WithServiceAsync<IShortLinkService, ShortLinkRecord>(async service =>
            (await service.CreateAsync(request, 7)).ShouldSucceed().Link);

    private Task<ShortLinkRecord> UpdateAsync(ShortLinkUpdate request) =>
        WithServiceAsync<IShortLinkService, ShortLinkRecord>(async service =>
            (await service.UpdateAsync(request)).ShouldSucceed().Link);

    private Task<ShortLinkStats> StatsAsync(long id) =>
        WithServiceAsync<IShortLinkService, ShortLinkStats>(async service =>
            (await service.GetStatsAsync(new ShortLinkStatsQuery { Id = id, Days = 7 })).ShouldSucceed());

    private async Task<ShortLinkRecord> FindAsync(string code)
    {
        await host.IndexShortLinksAsync();
        return await WithServiceAsync<IShortLinkService, ShortLinkRecord>(async service =>
            Assert.Single((await service.ListAsync(new ShortLinkParams { Search = code })).ShouldSucceed().Links));
    }

    private Task<ShortLinkOutcome> OpenAsync(string code, string referrer = "", string userAgent = Browser, bool skipCount = false) =>
        WithServiceAsync<IShortLinkVisitService, ShortLinkOutcome>(async service =>
            (await service.OpenAsync(new ShortLinkVisit
            {
                Code = code, Referrer = referrer, UserAgent = userAgent, Host = "vietblog.vn", SkipCount = skipCount
            })).ShouldSucceed());

    private Task<ShortLinkOutcome> UnlockAsync(string code, string password) =>
        WithServiceAsync<IShortLinkVisitService, ShortLinkOutcome>(async service =>
            (await service.UnlockAsync(new ShortLinkUnlock { Code = code, Password = password, UserAgent = Browser })).ShouldSucceed());

    private Task<Contracts.Results.ServiceResult<SharedLink>> ShareAsync(ShareTarget target) =>
        WithServiceAsync<IShortLinkVisitService, Contracts.Results.ServiceResult<SharedLink>>(service => service.ShareAsync(target));

    private async Task<TResult> WithServiceAsync<TService, TResult>(Func<TService, Task<TResult>> run) where TService : notnull
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        return await run(scope.ServiceProvider.GetRequiredService<TService>());
    }

    private async Task EditRowAsync(long id, string set)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var sql = $"UPDATE short_links SET {set} WHERE id = {id}";
        await scope.ServiceProvider.GetRequiredService<PostDbContext>().Database.ExecuteSqlRawAsync(sql);
    }

    private async Task<PostEntity> AddPostAsync(Action<PostEntity>? change = null)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var post = new PostEntity
        {
            AuthorId = Random.Shared.Next(1000, int.MaxValue), Title = "Bài thử", Slug = $"short-{Guid.NewGuid():N}", Content = "x",
            Status = "published", PublishedAt = DateTime.UtcNow.AddMinutes(-1), CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
        };
        change?.Invoke(post);
        db.Posts.Add(post);
        await db.SaveChangesAsync();
        return post;
    }

    private async Task ChangePostAsync(long id, Action<PostEntity> change)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        change(await db.Posts.SingleAsync(post => post.Id == id));
        await db.SaveChangesAsync();
    }
}
