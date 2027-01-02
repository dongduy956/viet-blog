using System.Text.Json;
using Contracts.Protos.Assistant;
using Contracts.Protos.Auth;
using Contracts.Protos.Common;
using Contracts.Protos.Jobs;
using Contracts.Protos.Media;
using Contracts.Protos.Notification;
using Contracts.Protos.Post;
using Google.Protobuf;
using Grpc.Core;
using ModelContextProtocol.Protocol;
using AuthBatch = Contracts.Protos.Auth.BatchDeletion;
using PostBatch = Contracts.Protos.Post.BatchDeletion;

namespace Tests;

/// <param name="Request">What the owning service must receive once the person confirmed.</param>
public sealed record ActionSample(string Tool, Type Request, Dictionary<string, object?> Arguments);

public static class ActionSamples
{
    private static readonly string[] X = ["x"];
    private static readonly string[] Lan = ["Lan"];

    /// <summary>A call for every tool that changes something, for services that answer with <see cref="site_tools_test.Poison"/>.</summary>
    public static readonly ActionSample[] All =
    [
        new("admin_comments_moderate", typeof(CommentBatchStatusUpdate), new() { ["action"] = "approve" }),
        new("admin_comments_delete", typeof(PostBatch), new() { ["status"] = "spam" }),
        new("admin_short_links_create", typeof(ShortLinkCreation), new() { ["target"] = "https://example.org/news" }),
        new("admin_short_links_update", typeof(ShortLinkUpdate), new() { ["code"] = "x", ["active"] = false }),
        new("admin_short_links_delete", typeof(PostBatch), new() { ["codes"] = X }),
        new("admin_posts_create", typeof(PostCreation), new() { ["title"] = "Docker", ["content"] = "Nội dung", ["tags"] = X }),
        new("admin_posts_update", typeof(PostUpdate), new() { ["posts"] = X, ["status"] = "published" }),
        new("admin_posts_delete", typeof(PostBatch), new() { ["posts"] = X }),
        new("admin_taxonomy_create", typeof(CategoryCreation), new() { ["kind"] = "categories", ["name"] = "Du lịch" }),
        new("admin_taxonomy_update", typeof(TagUpdate), new() { ["kind"] = "tags", ["name"] = "x", ["active"] = false }),
        new("admin_taxonomy_delete", typeof(PostBatch), new() { ["kind"] = "series", ["names"] = X }),
        new("admin_users_create", typeof(UserCreation), new() { ["name"] = "An", ["email"] = "an@site.example" }),
        new("admin_users_update", typeof(UserUpdate), new() { ["user"] = "Lan", ["active"] = false }),
        new("admin_users_delete", typeof(AuthBatch), new() { ["users"] = Lan }),
        new("admin_roles_create", typeof(RoleCreation), new() { ["name"] = "Trưởng nhóm" }),
        new("admin_roles_update", typeof(RolePermissionUpsert), new() { ["role"] = "x", ["revoke"] = new[] { "x:x" } }),
        new("admin_roles_delete", typeof(AuthBatch), new() { ["roles"] = X }),
        new("admin_settings_update", typeof(SettingUpdate), new() { ["key"] = "x", ["value"] = "Tên mới" }),
        new("admin_media_delete", typeof(FileLookup), new() { ["files"] = Lan }),
        new("admin_export_start", typeof(UserExportParams), new() { ["kind"] = "users" }),
        new("admin_subscribers_stop", typeof(SubscriberLookup), new() { ["subscribers"] = new[] { "lan.private@example.com" } }),
        new("admin_subscribers_delete", typeof(SubscriptionBatchDeletion), new() { ["allInactive"] = true }),
        new("admin_broadcasts_create", typeof(BroadcastCreation), new() { ["subject"] = "Chào", ["content"] = "Tin mới" }),
        new("admin_broadcasts_delete", typeof(BroadcastBatchDeletion), new() { ["broadcasts"] = Lan }),
        new("my_library_update", typeof(PostTarget), new() { ["post"] = "x" }),
        new("my_follows_update", typeof(UserFollowTarget), new() { ["author"] = "Lan" }),
        new("my_comments_create", typeof(CommentCreation), new() { ["post"] = "x", ["text"] = "Hay quá" }),
        new("my_profile_update", typeof(CurrentUserUpdate), new() { ["name"] = "Lan" }),
        new("my_subscriptions_update", typeof(NewsletterSubscription), new() { ["action"] = "newsletter_subscribe" })
    ];
}

[Collection("assistant_api")]
public class assistant_actions_test(host_assistant host) : IAsyncLifetime
{
    private static readonly string Admin = host_assistant.CreateToken(host_assistant.AllPermissions);

    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    public static TheoryData<string> Tools => new(ActionSamples.All.Select(sample => sample.Tool));

    [Theory]
    [MemberData(nameof(Tools))]
    public async Task a_change_reaches_the_service_only_after_it_is_confirmed(string tool)
    {
        var sample = ActionSamples.All.Single(item => item.Tool == tool);
        host.Backend.Fill = message => site_tools_test.Poison(message, 0);

        var action = await PrepareAsync(tool, sample.Arguments);

        Assert.NotEmpty(action.Title);
        Assert.DoesNotContain(host.Backend.Requests, request => request.GetType() == sample.Request);
        var result = await RunAsync(action, Admin);
        Assert.Null(result.Result);
        Assert.NotEmpty(result.Message);
        Assert.Contains(host.Backend.Requests, request => request.GetType() == sample.Request);
    }

    [Fact]
    public async Task every_tool_that_prepares_a_change_has_a_sample()
    {
        await using var client = await host.ConnectAsync(Admin);

        var tools = (await client.ListToolsAsync()).Select(tool => tool.Name)
            .Where(name => name.Split('_')[^1] is "create" or "update" or "delete" or "moderate" or "start" or "stop");

        Assert.Equal(ActionSamples.All.Select(sample => sample.Tool).Order(), tools.Order());
    }

    [Fact]
    public async Task chat_shortens_a_url_only_on_confirmation_and_keeps_the_generated_password_out_of_chat()
    {
        host.Model.Uses("admin_short_links_create", new()
        {
            ["target"] = "example.org/news", ["code"] = "SALE", ["utmCampaign"] = "spring",
            ["generatePassword"] = true, ["expiresAt"] = "2099-04-30"
        }).Says("Xem lại và xác nhận nhé.");
        var action = Assert.Single((await AskAsync("Rút gọn example.org/news", Admin))[^1].Actions);
        Assert.Equal(0, host.Backend.CountOf<ShortLinkCreation>());
        Assert.Contains(action.Details, line => line.Contains("https://example.org/news"));
        host.Backend.On("CreateShortLink", new ShortLinkDetail
        {
            Link = new ShortLinkRecord { Code = "sale", ShortUrl = "https://site.example/s/sale" }
        });
        var result = await RunAsync(action, Admin);
        var sent = host.Backend.Sent<ShortLinkCreation>();
        Assert.Equal(("sale", "url", "spring"), (sent.Code, sent.TargetType, sent.UtmCampaign));
        Assert.StartsWith("2099-04-30T16:59:59.999999", sent.ExpiresAt);
        Assert.Equal(16, sent.Password.Length);
        Assert.Equal(sent.Password, result.Secret);
        Assert.DoesNotContain(result.Secret, host.Model.Transcript);
        Assert.Contains("https://site.example/s/sale", result.Message);
        Assert.Equal("/s/sale", Assert.Single(result.References).Url);
    }

    [Fact]
    public async Task updating_a_link_by_url_preserves_omitted_fields_and_only_removes_password_when_requested()
    {
        var detail = new ShortLinkDetail
        {
            Link = new ShortLinkRecord { Id = 72, Code = "sale", ShortUrl = "/s/sale", HasPassword = true }
        };
        host.Backend.On("GetShortLink", detail);
        host.Backend.On("UpdateShortLink", detail);
        var action = await PrepareAsync("admin_short_links_update", new()
        {
            ["code"] = "https://site.example/s/SALE?utm_source=chat", ["passwordMode"] = "remove", ["note"] = ""
        });
        Assert.Equal("sale", host.Backend.Sent<ShortLinkLookup>().Code);
        Assert.True(action.Dangerous);
        var result = await RunAsync(action, Admin);
        var sent = host.Backend.Sent<ShortLinkUpdate>();
        Assert.Equal(72, sent.Id);
        Assert.True(sent.HasPassword && sent.HasNote);
        Assert.Equal("", sent.Password);
        Assert.Empty(sent.TargetUrl);
        Assert.False(sent.HasTargetType || sent.HasIsActive || sent.HasExpiresAt || sent.HasUtmCampaign);
        Assert.Empty(result.Secret);
    }

    [Fact]
    public async Task short_link_create_rechecks_permission_at_confirmation()
    {
        var action = await PrepareAsync("admin_short_links_create", new() { ["target"] = "https://example.org" });
        var denied = await RunAsync(action, host_assistant.CreateToken("short_links:1"));
        Assert.NotNull(denied.Result);
        Assert.Equal(0, host.Backend.CountOf<ShortLinkCreation>());
    }

    [Fact]
    public async Task short_link_export_preserves_false_password_filter()
    {
        var action = await PrepareAsync("admin_export_start", new()
        {
            ["kind"] = "short_links", ["format"] = "csv", ["targetType"] = "post",
            ["state"] = "active", ["origin"] = "share", ["hasPassword"] = false
        });
        host.Backend.On("CreateShortLinkExport", new JobRecord());
        await RunAsync(action, Admin);
        var sent = host.Backend.Sent<ShortLinkExportParams>();
        Assert.Equal(("csv", "post", "active", "share"), (sent.Format, sent.TargetType, sent.Status, sent.Origin));
        Assert.True(sent.HasHasPassword);
        Assert.False(sent.HasPassword);
    }

    [Fact]
    public async Task approving_comments_in_the_chat_waits_for_the_person()
    {
        GivenComments(3);
        host.Model.Uses("admin_comments_moderate", new() { ["action"] = "approve" }).Says("Mình chuẩn bị duyệt 3 bình luận, bạn bấm Xác nhận nhé.");

        var done = (await AskAsync("Duyệt hết bình luận đang chờ", Admin))[^1];

        var action = Assert.Single(done.Actions);
        Assert.Equal(("Duyệt 3 bình luận", false), (action.Title, action.Dangerous));
        Assert.Equal(3, action.Details.Count);
        Assert.Equal("pending", host.Backend.Sent<AdminCommentParams>().Status);
        Assert.Equal(0, host.Backend.CountOf<CommentBatchStatusUpdate>());
        Assert.Contains("NOT done yet", host.Model.Transcript);
        Assert.DoesNotContain("SetCommentStatus", host.Model.Transcript);

        host.Backend.On("UpdateCommentStatuses", new CommentModerationResult { UpdatedCount = 3 });
        var result = await RunAsync(action, Admin);

        Assert.Equal("Đã duyệt 3 bình luận.", result.Message);
        Assert.Equal("/admin/comments", Assert.Single(result.References).Url);
        var sent = host.Backend.Sent<CommentBatchStatusUpdate>();
        Assert.Equal("approved", sent.Status);
        Assert.Equal([1, 2, 3], sent.Ids);
        Assert.Equal($"Bearer {Admin}", host.Backend.Authorization);
    }

    // A small model sometimes stops after the tool. The card says enough.
    [Fact]
    public async Task a_prepared_change_is_shown_even_without_an_answer()
    {
        GivenComments(1);
        host.Model.Uses("admin_comments_moderate", new() { ["action"] = "spam" }).Says(" ");

        Assert.Equal("Đánh dấu 1 bình luận là spam", Assert.Single((await AskAsync("Đánh dấu spam", Admin))[^1].Actions).Title);
    }

    [Fact]
    public async Task one_answer_holds_at_most_five_changes()
    {
        for (var index = 0; index < 4; index++)
        {
            var batch = index;
            host.Model.Script.Enqueue((_, _) => Task.FromResult(new Microsoft.Extensions.AI.ChatMessage(Microsoft.Extensions.AI.ChatRole.Assistant,
                [.. Enumerable.Range(0, 2).SelectMany(item => ScriptedChatClient.ToolCall("admin_taxonomy_create",
                    new() { ["kind"] = "tags", ["name"] = $"Thẻ {batch}{item}" }).Contents)])));
        }
        host.Model.Says("Mình chuẩn bị xong.");

        Assert.Equal(5, (await AskAsync("Tạo 8 thẻ", Admin))[^1].Actions.Count);
        Assert.Contains("one answer can hold 5 changes", host.Model.Transcript);
    }

    [Fact]
    public async Task a_role_without_the_permission_is_not_offered_the_change()
    {
        host.Model.Says("Bạn chưa có quyền.");

        await AskAsync("Duyệt bình luận", host_assistant.CreateToken("comments:1"));

        Assert.DoesNotContain("admin_comments_moderate", host.Model.Calls[0].Tools);
        Assert.Contains("admin_comments", host.Model.Calls[0].Tools);
    }

    [Theory]
    [InlineData("admin_taxonomy_create", "tags:2")]
    [InlineData("admin_taxonomy_delete", "tags:8")]
    public async Task a_shared_tool_checks_the_module_that_is_changed(string tool, string permission)
    {
        var text = await FailAsync(tool, new() { ["kind"] = "categories", ["name"] = "x", ["names"] = new[] { "x" } }, permission);

        Assert.Contains("permission on categories", text);
    }

    [Theory]
    [InlineData("vi", "Tài khoản của bạn không có quyền làm việc này.")]
    [InlineData("en", "Your account is not allowed to do this.")]
    public async Task the_owning_service_has_the_last_word(string locale, string message)
    {
        host.Backend.On("DeletePosts", new Contracts.Protos.Post.BatchDeletionResult { Result = Failed(403, "forbidden") });

        var result = await RunAsync(new AssistantAction { Operation = "DeletePosts", Arguments = """{"ids":[1]}""" },
            host_assistant.CreateToken(), locale);

        Assert.Equal((403, message), (result.Result.StatusCode, result.Result.Errors[0].Message));
    }

    [Theory]
    [InlineData("full_access_required", "vi", "toàn quyền")]
    [InlineData("full_access_required", "en", "full access")]
    [InlineData("system_role_read_only", "vi", "vai trò hệ thống")]
    [InlineData("system_role_read_only", "en", "built-in role")]
    [InlineData("permission_not_held", "vi", "quyền mà chính bạn đang có")]
    [InlineData("permission_not_held", "en", "that you have yourself")]
    [InlineData("stronger_account", "vi", "mọi quyền của tài khoản này")]
    [InlineData("stronger_account", "en", "every permission of this account")]
    [InlineData("publish_permission_required", "vi", "quyền Xuất bản")]
    [InlineData("publish_permission_required", "en", "publish permission")]
    public async Task a_protected_account_or_role_is_explained(string code, string locale, string expected)
    {
        host.Backend.On("DeleteUsers", new Contracts.Protos.Auth.BatchDeletionResult { Result = Failed(403, code) });

        var result = await RunAsync(new AssistantAction { Operation = "DeleteUsers", Arguments = """{"ids":[1]}""" },
            host_assistant.CreateToken("users:8"), locale);

        Assert.Equal(403, result.Result.StatusCode);
        Assert.Contains(expected, result.Result.Errors[0].Message);
    }

    [Theory]
    [InlineData("admin_users_create", "roles", "users:6")]
    [InlineData("admin_users_update", "addRoles", "users:4")]
    [InlineData("admin_users_update", "removeRoles", "users:4")]
    public async Task giving_or_taking_roles_needs_the_permission_to_update_roles(string tool, string argument, string permission)
    {
        var text = await FailAsync(tool, new()
        {
            ["name"] = "An", ["email"] = "an@site.example", ["user"] = "Lan", [argument] = new[] { "Editor" }
        }, permission, "roles:1");

        Assert.Contains("permission on roles", text);
    }

    [Theory]
    [InlineData("published", "posts:6", false)]
    [InlineData("draft", "posts:6", true)]
    [InlineData("published", "posts:22", true)]
    public async Task publishing_a_new_post_needs_the_publish_permission(string status, string permission, bool offered)
    {
        await using var client = await host.ConnectAsync(host_assistant.CreateToken(permission));

        var result = await client.CallToolAsync("admin_posts_create", new Dictionary<string, object?>
        {
            ["title"] = "Docker", ["content"] = "Nội dung", ["status"] = status
        });

        Assert.Equal(offered, !(result.IsError ?? false));
    }

    [Theory]
    [InlineData("published", "draft", "posts:7", false)]
    [InlineData("draft", "published", "posts:7", false)]
    [InlineData("published", "published", "posts:7", true)]
    [InlineData("keep", "published", "posts:7", true)]
    [InlineData("published", "draft", "posts:23", true)]
    public async Task changing_the_status_of_a_post_needs_the_publish_permission(
        string status, string current, string permission, bool offered)
    {
        var post = new PostDto { Id = 7, Title = "Docker", Slug = "docker", Status = current };
        host.Backend.On("ListPosts", new PostCatalog { Posts = { post } });
        host.Backend.On("GetPost", new PostDetail { Post = post });
        await using var client = await host.ConnectAsync(host_assistant.CreateToken(permission));

        var result = await client.CallToolAsync("admin_posts_update", new Dictionary<string, object?>
        {
            ["posts"] = new[] { "docker" }, ["status"] = status, ["featured"] = true
        });

        Assert.Equal(offered, !(result.IsError ?? false));
    }

    [Fact]
    public async Task a_role_is_only_offered_permissions_that_the_person_has()
    {
        host.Backend.On("GetRoles", new RoleCatalog { Roles = { new RoleProfileMessage { Id = 12, Name = "Biên tập viên", Code = "EDITOR" } } });
        host.Backend.On("GetModulePermissions", new ModulePermissions
        {
            Modules = { Module(1, "posts", ("read", 1), ("update", 4), ("delete", 0)), Module(2, "tags", ("delete", 0)) }
        });

        var text = await FailAsync("admin_roles_update", new()
        {
            ["role"] = "EDITOR", ["grant"] = new[] { "posts:update", "posts:delete", "tags:delete" }
        }, "roles:15", "tags:8");

        Assert.Contains("posts:delete", text);
        Assert.DoesNotContain("posts:update", text);
        Assert.DoesNotContain("tags:delete", text);
    }

    [Fact]
    public async Task guests_cannot_run_an_action()
    {
        var failure = await Assert.ThrowsAsync<RpcException>(() =>
            RunAsync(new AssistantAction { Operation = "DeletePosts", Arguments = """{"ids":[1]}""" }, null));

        Assert.Equal(StatusCode.Unauthenticated, failure.StatusCode);
        Assert.Empty(host.Backend.Requests);
    }

    [Theory]
    [InlineData("admin_posts_delete", """{"posts":["x"]}""")]
    [InlineData("String", "\"x\"")]
    [InlineData("DeletePosts", "{}")]
    [InlineData("DeletePosts", """{"ids":null}""")]
    [InlineData("DeletePosts", "not json")]
    [InlineData("DeletePosts", "null")]
    public async Task anything_but_a_prepared_command_is_refused(string operation, string arguments)
    {
        var result = await RunAsync(new AssistantAction { Operation = operation, Arguments = arguments }, Admin);

        Assert.Equal(400, result.Result.StatusCode);
        Assert.Empty(host.Backend.Requests);
    }

    [Fact]
    public async Task moderation_reads_every_page_and_skips_what_is_already_done()
    {
        var page = 0;
        host.Backend.On<AdminCommentParams>("ListAdminComments", request =>
        {
            page++;
            return page == 1
                ? new CommentCatalog { TotalCount = 3, After = "next", Comments = { Comment(1, "approved"), Comment(2, "spam") } }
                : new CommentCatalog { TotalCount = 3, Comments = { Comment(3, "pending") } };
        });

        var action = await PrepareAsync("admin_comments_moderate", new() { ["action"] = "approve", ["status"] = "any", ["search"] = "Lan" });

        Assert.Equal([2, 3], ArgumentsOf(action).GetProperty("ids").EnumerateArray().Select(id => id.GetInt64()));
        Assert.Equal(["", "next"], host.Backend.Requests.OfType<AdminCommentParams>().Select(request => request.After));
    }

    [Fact]
    public async Task deleting_comments_needs_a_filter()
    {
        Assert.Contains("every comment on the site", await FailAsync("admin_comments_delete", [], "comments:15"));
        Assert.Empty(host.Backend.Requests);
    }

    [Fact]
    public async Task updating_a_post_keeps_everything_that_was_not_mentioned()
    {
        var post = new PostDto
        {
            Id = 7, Title = "Docker cơ bản", Slug = "docker", Status = "draft", IsFeatured = true,
            Category = new CategoryProfileMessage { Id = 3, Name = "Công nghệ" },
            Tags = { new TagProfileMessage { Id = 4 }, new TagProfileMessage { Id = 5 } },
            Series = { new SeriesProfileMessage { Id = 6 } }
        };
        host.Backend.On("ListPosts", new PostCatalog { Posts = { post } });
        host.Backend.On("GetPost", new PostDetail { Post = post });
        host.Backend.On("UpdatePost", new PostDetail { Post = post });
        host.Backend.On<TagParams>("GetTagsCatalog", request => new TagCatalog
        {
            Tags = { new TagProfileMessage { Id = request.Search == "Cũ" ? 5 : 8, Name = request.Search } }
        });

        var action = await PrepareAsync("admin_posts_update", new()
        {
            ["posts"] = new[] { "docker cơ bản" }, ["status"] = "published", ["addTags"] = new[] { "Mới" }, ["removeTags"] = new[] { "Cũ" }
        });
        var result = await RunAsync(action, Admin);

        Assert.Equal(["Trạng thái: Bản nháp → Đã xuất bản", "Thêm thẻ: Mới", "Bỏ thẻ: Cũ"], action.Details);
        Assert.Equal("/admin/posts/7", result.References[0].Url);
        var sent = host.Backend.Sent<PostUpdate>();
        Assert.Equal((7, "published", 3, true), (sent.Id, sent.Status, sent.CategoryId, sent.IsFeatured));
        Assert.Equal([4, 8], sent.TagIds);
        Assert.Equal([6], sent.SeriesIds);
        // The service reads an empty text as "keep" and an unset summary as "not mentioned".
        Assert.Equal(("", "", "", false), (sent.Title, sent.Slug, sent.Content, sent.HasSummary));
    }

    [Fact]
    public async Task a_new_post_belongs_to_the_person_and_gets_a_free_slug()
    {
        host.Backend.On<PostCreation>("CreatePost", request => request.Slug == "hoc-csharp"
            ? new PostDetail { Result = Failed(409, "post_slug_taken") }
            : new PostDetail { Post = new PostDto { Id = 9, Title = request.Title } });

        var action = await PrepareAsync("admin_posts_create", new() { ["title"] = "Học C#", ["content"] = "# Mở đầu" });
        var result = await RunAsync(action, Admin);

        Assert.Equal("Tạo bài nháp: Học C#", action.Title);
        Assert.Equal("/admin/posts/9", result.References[0].Url);
        var sent = host.Backend.Requests.OfType<PostCreation>().Last();
        Assert.Equal((42, "draft", "markdown", "hoc-csharp-20270101060000"), (sent.AuthorId, sent.Status, sent.ContentType, sent.Slug));
    }

    [Fact]
    public async Task switching_off_a_category_keeps_its_parent_and_order()
    {
        var category = new CategoryProfileMessage { Id = 2, Name = "Du lịch", ParentId = 1, SortOrder = 5, IsActive = true };
        host.Backend.On("GetCategoriesCatalog", new CategoryCatalog { Categories = { category } });
        host.Backend.On("GetCategory", new CategoryDetail { Category = category });
        host.Backend.On("UpdateCategory", new CategoryDetail { Category = category });

        await RunAsync(await PrepareAsync("admin_taxonomy_update", new() { ["kind"] = "categories", ["name"] = "du lich", ["active"] = false }), Admin);

        var sent = host.Backend.Sent<CategoryUpdate>();
        Assert.Equal((2, 1, 5, false), (sent.Id, sent.ParentId, sent.SortOrder, sent.IsActive));
    }

    [Fact]
    public async Task giving_a_role_keeps_the_other_roles_and_the_lock()
    {
        GivenAccount(7, "Nguyễn Lan", isActive: false, 11);
        host.Backend.On("GetRoles", new RoleCatalog { Roles = { new RoleProfileMessage { Id = 12, Name = "Biên tập viên", Code = "EDITOR" } } });

        var action = await PrepareAsync("admin_users_update", new() { ["user"] = "Nguyễn Lan", ["addRoles"] = new[] { "biên tập viên" }, ["bio"] = "Mới" });
        await RunAsync(action, Admin);

        Assert.True(action.Dangerous);
        Assert.False(host.Backend.Sent<UserUpdate>().IsActive);
        Assert.Equal([11, 12], host.Backend.Sent<UserRoleUpsert>().RoleIds);
    }

    [Fact]
    public async Task a_new_account_gets_a_password_that_only_the_person_sees()
    {
        host.Backend.On("GetRoles", new RoleCatalog { Roles = { new RoleProfileMessage { Id = 12, Name = "Editor", Code = "EDITOR" } } });
        host.Backend.On("CreateUser", new CreatedUser { Id = 99 });
        host.Backend.On("UpsertRoles", new UpdatedUser { Result = Failed(500, "down") });

        var action = await PrepareAsync("admin_users_create",
            new() { ["name"] = "Trần An", ["email"] = "an@site.example", ["roles"] = new[] { "Editor" } });
        var result = await RunAsync(action, Admin);

        var sent = host.Backend.Sent<UserCreation>();
        Assert.Equal(("an", "an@site.example", 42), (sent.Username, sent.Email, sent.ActorId));
        Assert.Equal(14, sent.Password.Length);
        Assert.DoesNotContain(sent.Password, action.ToString());
        // The account exists although giving the role failed, so the password is not lost.
        Assert.Equal(sent.Password, result.Secret);
        Assert.Contains("chưa gán được", result.Message);
    }

    [Fact]
    public async Task nobody_locks_or_deletes_themselves()
    {
        GivenAccount(42, "Chính Mình", isActive: true);

        Assert.Contains("cannot lock", await FailAsync("admin_users_update", new() { ["user"] = "Chính Mình", ["active"] = false }, "users:15"));
        Assert.Contains("cannot delete", await FailAsync("admin_users_delete", new() { ["users"] = new[] { "Chính Mình" } }, "users:15"));
    }

    [Fact]
    public async Task changing_one_permission_keeps_the_others_of_the_module()
    {
        host.Backend.On("GetRoles", new RoleCatalog { Roles = { new RoleProfileMessage { Id = 12, Name = "Biên tập viên", Code = "EDITOR" } } });
        host.Backend.On("GetRole", new RoleDetail { Role = new RoleProfileMessage { Id = 12, Name = "Biên tập viên", IsActive = true } });
        host.Backend.On("GetModulePermissions", new ModulePermissions
        {
            Modules =
            {
                Module(1, "posts", ("read", 1), ("update", 4), ("delete", 0)),
                Module(2, "tags", ("read", 1), ("delete", 0))
            }
        });

        var action = await PrepareAsync("admin_roles_update", new() { ["role"] = "EDITOR", ["grant"] = new[] { "posts:delete" }, ["revoke"] = new[] { "posts:update" } });
        await RunAsync(action, Admin);

        var module = Assert.Single(host.Backend.Sent<RolePermissionUpsert>().Modules);
        Assert.Equal(1, module.ModuleId);
        Assert.Equal([("read", true), ("update", false), ("delete", true)], module.Actions.Select(item => (item.ActionCode, item.IsGranted)));
        Assert.Equal(0, host.Backend.CountOf<RoleUpdate>());
        Assert.Contains("posts:read", await FailAsync("admin_roles_update", new() { ["role"] = "EDITOR", ["grant"] = new[] { "posts:fly" } }, "roles:15"));
    }

    [Fact]
    public async Task built_in_roles_are_protected_before_and_after_confirming()
    {
        var role = new RoleProfileMessage { Id = 1, Name = "Quản trị", Code = "ADMIN", IsSystem = true };
        host.Backend.On("GetRoles", new RoleCatalog { Roles = { role } });
        host.Backend.On("GetRole", new RoleDetail { Role = role });

        Assert.Contains("vai trò hệ thống", await FailAsync("admin_roles_delete", new() { ["roles"] = new[] { "ADMIN" } }, "roles:15"));
        var result = await RunAsync(new AssistantAction { Operation = "DeleteRoles", Arguments = """{"ids":[1]}""" }, Admin);

        Assert.Equal(400, result.Result.StatusCode);
        Assert.Equal(0, host.Backend.CountOf<AuthBatch>());
    }

    [Fact]
    public async Task a_setting_keeps_its_type_and_visibility()
    {
        host.Backend.On("GetSettings", new SettingCatalog
        {
            Settings = { new SettingMessage { Key = "content.registration_enabled", Value = "true", ValueType = "boolean", Description = "Cho đăng ký", IsPublic = true } }
        });

        Assert.Contains("true or false", await FailAsync("admin_settings_update",
            new() { ["key"] = "content.registration_enabled", ["value"] = "tắt" }, "settings:15"));
        var action = await PrepareAsync("admin_settings_update", new() { ["key"] = "content.registration_enabled", ["value"] = "False" });
        await RunAsync(action, Admin);

        Assert.Contains("Hiện tại: Bật", action.Details);
        var sent = Assert.Single(host.Backend.Sent<SettingUpdate>().Settings);
        Assert.Equal(("false", "boolean", "Cho đăng ký", true), (sent.Value, sent.ValueType, sent.Description, sent.IsPublic));
    }

    [Fact]
    public async Task a_broadcast_goes_to_everybody_subscribed()
    {
        host.Backend.On("GetNewsletterSubscriptions", new SubscriberCatalog
        {
            Subscribers = { new SubscriberProfile { Id = 1, Email = "a@site.example" }, new SubscriberProfile { Id = 2, Email = "b@site.example" } }
        });

        var action = await PrepareAsync("admin_broadcasts_create", new()
        {
            ["subject"] = "Tin tuần", ["content"] = "Chào bạn\n\n1 < 2", ["sendAt"] = "2099-01-02 08:30"
        });
        var result = await RunAsync(action, Admin);

        Assert.Equal(("Gửi email tới 2 người", true), (action.Title, action.Dangerous));
        Assert.Equal("Đã hẹn gửi tới 2 người lúc 08:30 02/01/2099.", result.Message);
        var sent = host.Backend.Sent<BroadcastCreation>();
        Assert.Equal(("email", "2099-01-02T01:30:00Z"), (sent.Channel, sent.ScheduledAt.ToDateTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'")));
        Assert.Equal([(1, "a@site.example"), (2, "b@site.example")], sent.Recipients.Select(item => (item.SubscriberId, item.Address)));
        Assert.Contains("Chào bạn</p>", sent.Content);
        Assert.Contains("1 &lt; 2", sent.Content);
        Assert.All(host.Backend.Requests.OfType<SubscriberParams>(), request => Assert.True(request.IsActive));
    }

    [Fact]
    public async Task a_broadcast_that_cannot_be_sent_is_explained_before_confirming()
    {
        Assert.Contains("Chưa có ai", await FailAsync("admin_broadcasts_create", new() { ["subject"] = "a", ["content"] = "b" }, "notifications:15"));
        Assert.Contains("already over", await FailAsync("admin_broadcasts_create",
            new() { ["subject"] = "a", ["content"] = "b", ["sendAt"] = "2026-12-31 08:00" }, "notifications:15"));
        host.Backend.On<SubscriberParams>("GetNewsletterSubscriptions", _ => new SubscriberCatalog
        {
            After = "more", Subscribers = { Enumerable.Range(1, 100).Select(id => new SubscriberProfile { Id = id, Email = $"{id}@site.example" }) }
        });
        Assert.Contains("500", await FailAsync("admin_broadcasts_create", new() { ["subject"] = "a", ["content"] = "b" }, "notifications:15"));
    }

    [Fact]
    public async Task a_subscriber_is_only_matched_by_the_complete_address()
    {
        host.Backend.On("GetNewsletterSubscriptions", new SubscriberCatalog { Subscribers = { new SubscriberProfile { Id = 1, Email = "lan@site.example" } } });

        var text = await FailAsync("admin_subscribers_stop", new() { ["subscribers"] = new[] { "lan" } }, "notifications:15");

        Assert.DoesNotContain("site.example", text);
    }

    [Fact]
    public async Task a_waiting_broadcast_cannot_be_deleted()
    {
        host.Backend.On("ListBroadcasts", new BroadcastCatalog { Broadcasts = { new BroadcastRecord { Id = "5", Subject = "Tin", Status = "pending" } } });

        Assert.Contains("not finished", await FailAsync("admin_broadcasts_delete", new() { ["broadcasts"] = new[] { "5" } }, "notifications:15"));
    }

    [Fact]
    public async Task a_reply_goes_to_the_comment_of_the_named_person()
    {
        host.Backend.On("GetPublicPost", new PostDetail { Post = new PostDto { Id = 11, Title = "Docker", Slug = "docker" } });
        host.Backend.On("ListComments", new CommentCatalog
        {
            Comments = { new CommentDto { Id = 5, AuthorName = "Minh", Content = "a" }, new CommentDto { Id = 6, AuthorName = "Lan", Content = "b" } }
        });

        await RunAsync(await PrepareAsync("my_comments_create", new() { ["post"] = "docker", ["text"] = "Cảm ơn", ["replyTo"] = "lan" }), Admin);

        var sent = host.Backend.Sent<CommentCreation>();
        Assert.Equal((11, 6, 42, "Cảm ơn"), (sent.PostId, sent.ParentId, sent.UserId, sent.Content));
    }

    [Fact]
    public async Task own_profile_sends_only_what_changed()
    {
        await RunAsync(await PrepareAsync("my_profile_update", new() { ["bio"] = "Mới" }), Admin);

        var sent = host.Backend.Sent<CurrentUserUpdate>();
        Assert.Equal((false, "Mới", false, false), (sent.HasDisplayName, sent.Bio, sent.HasEmail, sent.HasUsername));
    }

    private void GivenComments(int count) => host.Backend.On("ListAdminComments", new CommentCatalog
    {
        TotalCount = count, Comments = { Enumerable.Range(1, count).Select(id => Comment(id, "pending")) }
    });

    private void GivenAccount(long id, string name, bool isActive, params long[] roles)
    {
        var assigned = roles.Select(role => new UserRoleMessage { Id = role }).ToList();
        host.Backend.On("GetUsers", new UserCatalog { Users = { new UserProfileMessage { Id = id, DisplayName = name, IsActive = isActive, Roles = { assigned } } } });
        host.Backend.On("GetUser", new UserDetail { Id = id, DisplayName = name, IsActive = isActive, Roles = { assigned } });
    }

    private void GivenPost(string content)
    {
        var post = new PostDto { Id = 7, Title = "Docker cơ bản", Slug = "docker-co-ban", Status = "published" };
        host.Backend.On("ListPosts", new PostCatalog { Posts = { post } });
        var full = post.Clone();
        full.Content = content;
        host.Backend.On("GetPost", new PostDetail { Post = full });
        host.Backend.On("UpdatePost", new PostDetail { Post = full });
    }

    private const string Article = "Xem ![ảnh](/a.png) và [trang chủ](https://site.example).\n\nDokcer chạy\nứng dụng. Dokcer nhẹ. Bài này giải thích cách cài đặt và cách dùng cho người mới bắt đầu.";

    [Fact]
    public async Task correcting_words_keeps_the_rest_of_the_text()
    {
        GivenPost(Article);

        var action = await PrepareAsync("admin_posts_update", new()
        {
            ["posts"] = new[] { "Docker cơ bản" }, ["findText"] = "Dokcer", ["replaceWith"] = "Docker", ["appendText"] = "Hết."
        });
        await RunAsync(action, Admin);

        Assert.Contains(action.Details, line => line.Contains("2 chỗ") && line.Contains("“Dokcer” → “Docker”"));
        Assert.Equal(Article.Replace("Dokcer", "Docker") + "\n\nHết.", host.Backend.Sent<PostUpdate>().Content);
    }

    // Stored as published, but readers do not see it before its time.
    [Theory]
    [InlineData("published", true)]
    [InlineData("keep", false)]
    public async Task a_scheduled_post_goes_online_only_when_asked(string status, bool now)
    {
        var post = new PostDto
        {
            Id = 7, Title = "Docker", Slug = "docker", Status = "published",
            PublishedAt = host.Time.Now.AddDays(1).ToString("O")
        };
        host.Backend.On("ListPosts", new PostCatalog { Posts = { post } });
        host.Backend.On("GetPost", new PostDetail { Post = post });
        host.Backend.On("UpdatePost", new PostDetail { Post = post });

        var action = await PrepareAsync("admin_posts_update", new()
        {
            ["posts"] = new[] { "Docker" }, ["status"] = status, ["featured"] = true
        });
        await RunAsync(action, Admin);

        Assert.Equal(now, action.Details.Any(line => line.Contains("Đã lên lịch") && line.Contains("Đã xuất bản")));
        Assert.Equal(now ? host.Time.Now : null, host.Backend.Sent<PostUpdate>().PublishAt?.ToDateTimeOffset());
    }

    // The model reads posts without line breaks.
    [Fact]
    public async Task words_are_found_across_a_line_break()
    {
        GivenPost(Article);

        await RunAsync(await PrepareAsync("admin_posts_update", new()
        {
            ["posts"] = new[] { "Docker cơ bản" }, ["findText"] = "chạy ứng dụng", ["replaceWith"] = "$1 chạy app"
        }), Admin);

        Assert.Contains("Dokcer $1 chạy app.", host.Backend.Sent<PostUpdate>().Content);
    }

    [Fact]
    public async Task replacing_the_whole_text_says_what_is_replaced()
    {
        GivenPost(Article);

        var action = await PrepareAsync("admin_posts_update", new() { ["posts"] = new[] { "Docker cơ bản" }, ["content"] = "Mới" });

        Assert.True(action.Dangerous);
        Assert.Contains(action.Details, line => line.Contains($"{Article.Length} ký tự, 1 ảnh, 1 liên kết") && line.Contains("Lịch sử phiên bản"));
    }

    [Fact]
    public async Task text_the_model_cannot_know_is_refused()
    {
        GivenPost(Article);
        string[] posts = ["Docker cơ bản"];

        Assert.Contains("not in the post", await FailAsync("admin_posts_update", new() { ["posts"] = posts, ["findText"] = "xem và" }, "posts:15"));
        Assert.Contains("[hidden]", await FailAsync("admin_posts_update", new() { ["posts"] = posts, ["content"] = "Gọi [hidden]" }, "posts:15"));
    }

    [Theory]
    [InlineData("Xem và trang chủ. Docker chạy ứng dụng. Docker nhẹ. Bài này giải thích cách cài đặt và cách dùng cho người mới bắt đầu.")]
    [InlineData("Xem ![ảnh](/a.png) và [trang chủ](https://site.example). Dokcer chạy ứng dụng. Dokcer nhẹ. Bài này giải thích cách cài đặt và cách dùng cho người mới bắt đầu.")]
    public async Task a_copy_of_the_old_text_is_refused(string copy)
    {
        GivenPost(Article);

        Assert.Contains("findText", await FailAsync("admin_posts_update",
            new() { ["posts"] = new[] { "Docker cơ bản" }, ["content"] = copy }, "posts:15"));
    }

    [Fact]
    public async Task a_text_that_changed_before_confirming_is_left_alone()
    {
        GivenPost(Article);
        var action = await PrepareAsync("admin_posts_update", new()
        {
            ["posts"] = new[] { "Docker cơ bản" }, ["findText"] = "Dokcer", ["replaceWith"] = "Docker"
        });
        GivenPost("Đã sửa rồi.");

        var result = await RunAsync(action, Admin);

        Assert.Equal(400, result.Result.StatusCode);
        Assert.Equal(0, host.Backend.CountOf<PostUpdate>());
    }

    [Fact]
    public async Task a_similar_name_is_never_changed()
    {
        host.Backend.On("GetRoles", new RoleCatalog { Roles = { new RoleProfileMessage { Id = 1, Name = "Quản trị viên demo", Code = "ADMIN", IsActive = true } } });
        host.Backend.On("GetUsers", new UserCatalog
        {
            Users =
            {
                new UserProfileMessage { Id = 2, DisplayName = "Nguyễn Văn Anh", Username = "anh", Email = "van.an@site.example" },
                new UserProfileMessage { Id = 3, DisplayName = "Văn An", Username = "vanan", Email = "x@site.example" }
            }
        });
        GivenPost(Article);

        var refused = await FailAsync("admin_users_update",
            new() { ["user"] = "anh", ["addRoles"] = new[] { "Quản trị viên nội dung" } }, "users:15", "roles:15");
        Assert.Contains("No role matches", refused);
        Assert.Contains("Do not change another one instead", refused);
        Assert.Contains("No account matches", await FailAsync("admin_users_update", new() { ["user"] = "Nguyễn Văn An", ["active"] = false }, "users:15"));
        Assert.Contains("No account matches", await FailAsync("admin_users_delete", new() { ["users"] = new[] { "an@site.example" } }, "users:15"));
        Assert.Contains("No post matches", await FailAsync("admin_posts_delete", new() { ["posts"] = new[] { "Docker cơ bản nâng cao" } }, "posts:15"));
        Assert.True(host.Backend.Requests.OfType<UserParams>().First().MatchAllWords);
    }

    [Fact]
    public async Task a_switched_off_role_is_kept_when_another_one_is_given()
    {
        host.Backend.On("GetRoles", new RoleCatalog { Roles = { new RoleProfileMessage { Id = 9, Name = "Kiểm duyệt", Code = "MOD", IsActive = true } } });
        host.Backend.On("GetUsers", new UserCatalog { Users = { new UserProfileMessage { Id = 2, DisplayName = "Lan", Username = "lan" } } });
        host.Backend.On("GetUser", new UserDetail
        {
            Id = 2, DisplayName = "Lan", IsActive = true, Roles = { new UserRoleMessage { Id = 4 } }, InactiveRoles = { new UserRoleMessage { Id = 5 } }
        });

        await RunAsync(await PrepareAsync("admin_users_update", new() { ["user"] = "Lan", ["addRoles"] = new[] { "Kiểm duyệt" } }), Admin);

        Assert.Equal([4, 5, 9], host.Backend.Sent<UserRoleUpsert>().RoleIds.Order());
    }

    [Fact]
    public async Task moderation_never_widens_to_other_statuses_and_shows_a_mix()
    {
        Assert.Contains("already approved", await FailAsync("admin_comments_moderate",
            new() { ["action"] = "approve", ["status"] = "approved" }, "comments:15"));

        host.Backend.On("ListAdminComments", new CommentCatalog { TotalCount = 3, Comments = { Comment(1, "spam"), Comment(2, "pending"), Comment(3, "spam") } });
        var action = await PrepareAsync("admin_comments_moderate", new() { ["action"] = "approve", ["status"] = "any" });

        Assert.Equal("Hiện đang: 2 spam, 1 chờ duyệt", action.Details[0]);
    }

    [Fact]
    public async Task a_change_that_stops_halfway_is_not_reported_as_done()
    {
        host.Backend.On("GetPost", new PostDetail { Post = new PostDto { Id = 1, Title = "A" } });
        var calls = 0;
        host.Backend.On<PostUpdate>("UpdatePost", _ => ++calls < 3 ? new PostDetail { Post = new PostDto { Id = 1 } } : new PostDetail { Result = Failed(403, "forbidden") });

        var result = await RunAsync(new AssistantAction
        {
            Operation = "UpdatePosts",
            Arguments = """{"ids":[1,2,3,4],"title":null,"slug":null,"summary":null,"find":null,"replacement":null,"append":null,"content":null,"status":"published","featured":null,"categoryId":null,"addTagIds":[],"removeTagIds":[],"addSeriesIds":[],"removeSeriesIds":[]}"""
        }, Admin);

        Assert.True(result.Partial);
        Assert.Contains("2/4", result.Message);
        Assert.Contains("không có quyền", result.Message);
        Assert.Equal(3, host.Backend.CountOf<PostUpdate>());
    }

    [Theory]
    [InlineData("admin_broadcasts_create", "subject", "Tin", "content", "Chào {{ name }}", "Placeholders")]
    [InlineData("admin_export_start", "kind", "broadcasts", "search", "Tết", "cannot be limited by text")]
    public async Task what_the_service_would_ignore_is_refused(string tool, string key, string value, string otherKey, string otherValue, string reason) =>
        Assert.Contains(reason, await FailAsync(tool, new() { [key] = value, [otherKey] = otherValue }, "notifications:15"));

    [Theory]
    [InlineData("Dương Đông Duy")]
    [InlineData("@lan_tele")]
    public async Task a_telegram_subscriber_is_found_by_full_name_or_username(string name)
    {
        // The service looks for the whole text in one field at a time.
        host.Backend.On<SubscriberParams>("GetTelegramSubscriptions", request => request.Search is "Dương" or "lan_tele"
            ? new TelegramSubscriberCatalog { Subscribers = { new TelegramSubscriberProfile { Id = 6, FirstName = "Duy", LastName = "Dương Đông", TelegramUsername = "lan_tele" } } }
            : new TelegramSubscriberCatalog());

        await RunAsync(await PrepareAsync("admin_subscribers_stop", new() { ["subscribers"] = new[] { name }, ["channel"] = "telegram" }), Admin);

        Assert.Equal(6, host.Backend.Sent<SubscriberLookup>().Id);
    }

    private static CommentDto Comment(long id, string status) =>
        new() { Id = id, AuthorName = "Lan", Content = $"Bình luận {id}", Status = status, PostTitle = "Docker" };

    private static ModulePermissionMessage Module(long id, string code, params (string Code, long Mask)[] actions) => new()
    {
        ModuleId = id, ModuleCode = code, ModuleName = code,
        Actions = { actions.Select(action => new ActionPermissionMessage { ActionCode = action.Code, ActionName = action.Code, PermissionMask = action.Mask,
            ActionBitValue = action.Code switch { "read" => 1, "create" => 2, "update" => 4, "delete" => 8, _ => 16 } }) }
    };

    private static ResponseResult Failed(int statusCode, string code) => new()
    {
        Success = false, StatusCode = statusCode, Errors = { new ResponseError { Code = code, Message = "for developers" } }
    };

    private static JsonElement ArgumentsOf(AssistantAction action) => JsonDocument.Parse(action.Arguments).RootElement;

    /// <summary>Calls the tool the way the model does and returns the card the person would get.</summary>
    private async Task<AssistantAction> PrepareAsync(string tool, Dictionary<string, object?> arguments)
    {
        await using var client = await host.ConnectAsync(Admin);
        var result = await client.CallToolAsync(tool, arguments);
        Assert.False(result.IsError ?? false, JsonSerializer.Serialize(result.Content));
        var action = JsonSerializer.SerializeToElement(result.StructuredContent).GetProperty("action");
        return new AssistantAction
        {
            Operation = action.GetProperty("operation").GetString(),
            Arguments = action.GetProperty("arguments").GetRawText(),
            Title = action.GetProperty("title").GetString(),
            Details = { action.GetProperty("details").EnumerateArray().Select(detail => detail.GetString()) },
            Dangerous = action.GetProperty("dangerous").GetBoolean()
        };
    }

    private async Task<string> FailAsync(string tool, Dictionary<string, object?> arguments, params string[] permissions)
    {
        await using var client = await host.ConnectAsync(host_assistant.CreateToken(permissions));
        var result = await client.CallToolAsync(tool, arguments);
        Assert.True(result.IsError);
        return string.Concat(result.Content.OfType<TextContentBlock>().Select(block => block.Text));
    }

    private async Task<AssistantActionResult> RunAsync(AssistantAction action, string? token, string locale = "vi") =>
        await host.CreateGrpcClient().RunActionAsync(
            new AssistantActionRun { Operation = action.Operation, Arguments = action.Arguments, Locale = locale },
            token == null ? [] : new Metadata { { "Authorization", $"Bearer {token}" } });

    private async Task<List<AssistantAnswerPart>> AskAsync(string question, string token) =>
        await host.CreateGrpcClient().Ask(new AssistantQuestion { Message = question, Locale = "vi" },
            new Metadata { { "Authorization", $"Bearer {token}" } }).ResponseStream.ReadAllAsync().ToListAsync();
}
