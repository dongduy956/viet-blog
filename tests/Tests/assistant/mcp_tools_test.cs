using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using Assistant.Application.Tools;
using Contracts.Protos.Post;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Server;

namespace Tests;

[Collection("assistant_api")]
public class mcp_tools_test(host_assistant host) : IAsyncLifetime
{
    private static readonly string[] GuestTools =
    [
        "authors_detail", "authors_list", "posts_comments", "posts_detail", "posts_latest", "posts_most_discussed",
        "posts_most_viewed", "posts_search", "site_help", "site_info", "site_statistics", "topics_list"
    ];

    private static readonly string[] MemberTools =
    [
        "my_comments", "my_comments_create", "my_follows", "my_follows_update", "my_library", "my_library_update", "my_posts", "my_profile",
        "my_profile_update", "my_reading_stats", "my_subscriptions", "my_subscriptions_update"
    ];

    private static readonly string[] StaffTools =
        ["admin_dashboard", "admin_help", "admin_jobs", "admin_report", "admin_taxonomy"];

    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task guest_lists_only_public_tools()
    {
        await using var client = await host.ConnectAsync();

        var tools = await client.ListToolsAsync();

        Assert.Equal(GuestTools, tools.Select(tool => tool.Name).Order());
    }

    [Fact]
    public async Task signing_in_adds_personal_tools_only()
    {
        await using var client = await host.ConnectAsync(host_assistant.CreateToken());

        var tools = await client.ListToolsAsync();

        Assert.Equal(GuestTools.Concat(MemberTools).Order(), tools.Select(tool => tool.Name).Order());
    }

    // One permission opens the tools for it and the shared staff tools, which check the exact permission themselves.
    [Theory]
    [InlineData("posts:1", "admin_export_start admin_posts admin_readers")]
    [InlineData("posts:2", "admin_posts_create")]
    [InlineData("posts:4", "admin_posts_update")]
    [InlineData("posts:8", "admin_posts_delete")]
    [InlineData("comments:1", "admin_comments admin_export_start")]
    [InlineData("comments:4", "admin_comments_moderate")]
    [InlineData("comments:8", "admin_comments_delete")]
    [InlineData("users:1", "admin_export_start admin_user_detail admin_users")]
    [InlineData("users:2", "admin_users_create")]
    [InlineData("users:4", "admin_users_update")]
    [InlineData("users:8", "admin_users_delete")]
    [InlineData("roles:1", "admin_export_start admin_roles")]
    [InlineData("roles:2", "admin_roles_create")]
    [InlineData("roles:4", "admin_roles_update")]
    [InlineData("roles:8", "admin_roles_delete")]
    [InlineData("media:1", "admin_media")]
    [InlineData("media:8", "admin_media_delete")]
    [InlineData("notifications:1", "admin_broadcast_detail admin_broadcasts admin_export_start admin_subscribers")]
    [InlineData("notifications:4", "admin_broadcasts_create admin_subscribers_stop")]
    [InlineData("notifications:8", "admin_broadcasts_delete admin_subscribers_delete")]
    [InlineData("settings:1", "admin_settings admin_system_health")]
    [InlineData("settings:4", "admin_settings_update")]
    [InlineData("tags:1", "admin_export_start")]
    [InlineData("tags:2", "admin_taxonomy_create")]
    [InlineData("categories:4", "admin_taxonomy_update")]
    [InlineData("series:8", "admin_taxonomy_delete")]
    public async Task each_permission_opens_its_own_staff_tools(string permission, string expected)
    {
        await using var client = await host.ConnectAsync(host_assistant.CreateToken(permission));

        var tools = (await client.ListToolsAsync()).Select(tool => tool.Name).Where(name => name.StartsWith("admin_", StringComparison.Ordinal));

        Assert.Equal(expected.Split(' ', StringSplitOptions.RemoveEmptyEntries).Concat(StaffTools).Order(), tools.Order());
    }

    [Fact]
    public async Task guest_cannot_call_a_protected_tool()
    {
        await using var client = await host.ConnectAsync();

        await Assert.ThrowsAnyAsync<McpException>(async () => await client.CallToolAsync("test_secret"));

        Assert.Equal(0, host.SecretCalls.Count);
    }

    [Theory]
    [InlineData("posts:1", true)]
    [InlineData("posts:3", true)]
    [InlineData("posts:2", false)]
    [InlineData("users:1", false)]
    public async Task permission_reveals_the_tool(string permission, bool visible)
    {
        await using var client = await host.ConnectAsync(host_assistant.CreateToken(permission));

        var tools = await client.ListToolsAsync();

        Assert.Equal(visible, tools.Any(tool => tool.Name == "test_secret"));
        if (!visible) return;
        Assert.Contains("protected-figure", (await client.CallToolAsync("test_secret")).StructuredContent.ToString());
        Assert.Equal(1, host.SecretCalls.Count);
    }

    [Fact]
    public void every_tool_is_read_only_and_declares_access()
    {
        var tools = typeof(ToolText).Assembly.GetTypes().SelectMany(type => type.GetMethods())
            .Where(method => method.GetCustomAttribute<McpServerToolAttribute>() != null).ToList();

        Assert.NotEmpty(tools);
        Assert.All(tools, method =>
        {
            Assert.True(method.GetCustomAttribute<McpServerToolAttribute>()!.ReadOnly, method.Name);
            Assert.False(string.IsNullOrWhiteSpace(method.GetCustomAttribute<DescriptionAttribute>()?.Description), method.Name);
            // RequirePermission and RequireStaff are kinds of Authorize.
            Assert.True(method.IsDefined(typeof(AllowAnonymousAttribute)) || method.IsDefined(typeof(AuthorizeAttribute)),
                $"{method.Name} must declare who may use it.");
            Assert.All(method.GetParameters().Where(parameter => parameter.ParameterType != typeof(CancellationToken)),
                parameter => Assert.NotNull(parameter.GetCustomAttribute<DescriptionAttribute>()));
        });
    }

    [Fact]
    public async Task most_viewed_all_uses_the_popular_sort()
    {
        await CallAsync("posts_most_viewed", new() { ["period"] = "all", ["limit"] = 3 });

        var request = Assert.Single(host.Post.ListRequests);
        Assert.Equal("popular", request.SortBy);
        Assert.Equal(3, request.Limit);
        Assert.Empty(host.Post.RankingRequests);
    }

    [Fact]
    public async Task most_viewed_in_a_period_uses_the_period_ranking()
    {
        await CallAsync("posts_most_viewed", new() { ["period"] = "7d" });

        Assert.Equal("7d", Assert.Single(host.Post.RankingRequests).Period);
        Assert.Empty(host.Post.ListRequests);
    }

    [Fact]
    public async Task latest_and_search_send_their_own_filters()
    {
        await CallAsync("posts_latest", new() { ["limit"] = 2 });
        await CallAsync("posts_search", new() { ["keyword"] = " Docker " });

        Assert.Equal("", host.Post.ListRequests[0].SortBy);
        Assert.Equal("Docker", host.Post.ListRequests[1].Search);
    }

    [Fact]
    public async Task period_schema_lists_allowed_values()
    {
        await using var client = await host.ConnectAsync();
        var tool = (await client.ListToolsAsync()).Single(item => item.Name == "posts_most_viewed");

        var period = tool.JsonSchema.GetProperty("properties").GetProperty("period");

        Assert.Equal(["all", "24h", "7d", "30d"], period.GetProperty("enum").EnumerateArray().Select(value => value.GetString()));
    }

    [Theory]
    [InlineData(99, 10)]
    [InlineData(0, 1)]
    public async Task limit_is_clamped(int requested, int sent)
    {
        await CallAsync("posts_latest", new() { ["limit"] = requested });

        Assert.Equal(sent, Assert.Single(host.Post.ListRequests).Limit);
    }

    [Theory]
    [InlineData("vi", "all", "1.234 lượt xem")]
    [InlineData("en", "all", "1,234 views")]
    [InlineData("vi", "7d", "320 lượt xem trong 7 ngày")]
    [InlineData("en", "7d", "320 views in 7 days")]
    public async Task references_follow_locale(string locale, string period, string detail)
    {
        host.Post.Posts = [new PostDto { Title = "Top", Slug = "top", ViewCount = 1234, PublishedAt = "2026-12-05T00:00:00Z" }];
        host.Post.Ranked = [new RankedPost { Title = "Hot", Slug = "hot", ViewCount = 320, PublishedAt = "2026-12-05T00:00:00Z" }];

        var result = await CallAsync("posts_most_viewed", new() { ["period"] = period }, locale);

        var reference = Assert.Single(result.GetProperty("references").EnumerateArray());
        Assert.Equal(detail, reference.GetProperty("detail").GetString());
        Assert.Equal(period == "all" ? "/posts/top" : "/posts/hot", reference.GetProperty("url").GetString());
        Assert.Equal(period == "all" ? 1234 : 320, Assert.Single(result.GetProperty("data").EnumerateArray()).GetProperty("views").GetInt64());
    }

    // 20:00 UTC is already the next morning for readers in Vietnam, and that is the date the post page shows.
    [Theory]
    [InlineData("vi", "2026-12-05T03:00:00.0000000Z", "Đăng ngày 05/12/2026")]
    [InlineData("en", "2026-12-05T03:00:00.0000000Z", "Published Dec 5, 2026")]
    [InlineData("vi", "2026-12-04T20:00:00.0000000Z", "Đăng ngày 05/12/2026")]
    public async Task latest_references_show_the_publish_date(string locale, string publishedAt, string detail)
    {
        host.Post.Posts = [new PostDto { Title = "New", Slug = "new", PublishedAt = publishedAt }];

        var result = await CallAsync("posts_latest", [], locale);

        Assert.Equal(detail, result.GetProperty("references")[0].GetProperty("detail").GetString());
        Assert.StartsWith("2026-12-05T", result.GetProperty("data")[0].GetProperty("publishedAt").GetString());
    }

    [Fact]
    public async Task caller_token_reaches_the_post_service()
    {
        var token = host_assistant.CreateToken("posts:1");
        await using var client = await host.ConnectAsync(token);

        await client.CallToolAsync("posts_latest");

        Assert.Equal($"Bearer {token}", host.Post.Authorization);
    }

    // The Post service rejects expired tokens even for public data, so a guest request must not carry one.
    [Fact]
    public async Task expired_token_is_not_forwarded()
    {
        await using var client = await host.ConnectAsync(host_assistant.CreateToken(TimeSpan.FromMinutes(-1), "posts:1"));

        var result = await client.CallToolAsync("posts_latest");

        Assert.False(result.IsError ?? false);
        Assert.Null(host.Post.Authorization);
    }

    private async Task<JsonElement> CallAsync(string tool, Dictionary<string, object?> arguments, string locale = "vi")
    {
        await using var client = await host.ConnectAsync(locale: locale);
        var result = await client.CallToolAsync(tool, arguments);
        Assert.False(result.IsError ?? false, JsonSerializer.Serialize(result.Content));
        return JsonSerializer.SerializeToElement(result.StructuredContent);
    }
}
