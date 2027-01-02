using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Assistant.Application.Tools;
using Assistant.Application.Tools.Admin;
using Assistant.Application.Tools.Site;
using Contracts.Protos.Auth;
using Contracts.Protos.Common;
using Contracts.Protos.Jobs;
using Contracts.Protos.Media;
using Contracts.Protos.Notification;
using Contracts.Protos.Post;
using Contracts.Protos.Reporting;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using Grpc.Health.V1;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Tests;

/// <summary>Every question goes through the real MCP endpoint, as the model would ask it.</summary>
[Collection("assistant_api")]
public class site_tools_test(host_assistant host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // Names are typed from memory: without accents, in part, or in another case.
    [Theory]
    [InlineData("category", "cong nghe")]
    [InlineData("category", "Công Nghệ")]
    [InlineData("tag", "#c#")]
    [InlineData("series", "docker")]
    [InlineData("author", "minh anh")]
    [InlineData("author", "demo.author01")]
    [InlineData("author", "tác giả Nguyễn Minh Anh 1")]
    public async Task search_understands_names_as_people_type_them(string filter, string typed)
    {
        GivenSite();

        await CallAsync("posts_search", new() { [filter] = typed });

        var request = Assert.Single(host.Post.ListRequests);
        Assert.Equal(filter switch { "category" => "cong-nghe", "tag" => "csharp", "series" => "9", _ => "3" }, filter switch
        {
            "category" => request.CategorySlug,
            "tag" => request.TagSlug,
            "series" => request.SeriesId.ToString(),
            _ => request.AuthorId.ToString()
        });
        Assert.Equal("", request.Search);
    }

    [Fact]
    public async Task search_sends_every_filter()
    {
        await CallAsync("posts_search", new()
        {
            ["keyword"] = " sql ", ["readingTime"] = "short", ["publishedWithin"] = "7d", ["featured"] = true, ["sort"] = "popular"
        });

        var request = Assert.Single(host.Post.ListRequests);
        Assert.Equal(("sql", "<5", "7d", true, "popular"),
            (request.Search, Assert.Single(request.ReadingTimeRanges), request.PublishedSince, request.IsFeatured, request.SortBy));
    }

    // Somebody else with the same family name must not be taken for the person asked about.
    [Fact]
    public async Task a_person_is_only_matched_when_every_word_fits()
    {
        GivenSite();
        host.Backend.On("GetContentOverview", new ContentOverviewSummary { Authors = { new PublicAuthorStatistic { AuthorId = 7 } } });
        host.Backend.On<PublicUserQuery>("ListPublicUsers", request => new PublicUserCatalog
        {
            Users = { new PublicUserProfileMessage { Id = request.Ids.Count > 0 ? 7 : 8, DisplayName = request.Ids.Count > 0 ? "Nguyễn Văn Bình" : "Nguyễn Văn An" } }
        });

        var result = await CallAsync("posts_search", new() { ["author"] = "Nguyễn Văn An" });

        Assert.Equal(8, Assert.Single(host.Post.ListRequests).AuthorId);
        Assert.Equal("Counted only for author = Nguyễn Văn An.", result.GetProperty("note").GetString());
    }

    [Fact]
    public async Task a_name_shared_by_several_people_lists_them()
    {
        host.Backend.On("GetContentOverview", new ContentOverviewSummary { Authors = { new PublicAuthorStatistic { AuthorId = 1 } } });
        host.Backend.On("ListPublicUsers", new PublicUserCatalog
        {
            Users =
            {
                new PublicUserProfileMessage { Id = 1, DisplayName = "Lan Phạm", Username = "lan.pham" },
                new PublicUserProfileMessage { Id = 2, DisplayName = "Trần Lan", Username = "0912345678" },
                new PublicUserProfileMessage { Id = 3, DisplayName = "Landon", Username = "landon" }
            }
        });

        var error = await FailAsync("authors_detail", new() { ["author"] = "lan" });

        Assert.Contains("2 items match author \"lan\": Lan Phạm (lan.pham), Trần Lan ([hidden]).", error);
        // The one whose whole name was typed is not ambiguous.
        Assert.Equal("Trần Lan", (await CallAsync("authors_detail", new() { ["author"] = "Trần Lan" }))
            .GetProperty("data")[0].GetProperty("name").GetString());
        Assert.Equal("/authors/2", (await CallAsync("authors_detail", new() { ["author"] = "Trần Lan" }))
            .GetProperty("data")[0].GetProperty("url").GetString());
    }

    [Theory]
    [InlineData("posts_most_viewed", "period")]
    [InlineData("posts_most_discussed", "period")]
    [InlineData("posts_search", "publishedWithin")]
    public async Task rolling_periods_are_told_to_the_model(string tool, string parameter) =>
        Assert.Contains("last 30 days, not the calendar month", (await CallAsync(tool, new() { [parameter] = "30d" })).GetProperty("note").GetString());

    [Fact]
    public async Task a_post_waiting_for_its_time_is_not_called_published()
    {
        host.Backend.On("ListPosts", new PostCatalog
        {
            Posts = { new PostDto { Id = 5, Title = "Mai đăng", Slug = "mai-dang", Status = "published", PublishedAt = host.Time.Now.AddDays(1).ToString("O") } }
        });

        foreach (var tool in new[] { "admin_posts", "my_posts" })
        {
            var post = (await CallAsync(tool, [], "posts:1")).GetProperty("data")[0];
            Assert.Equal(("scheduled", "/admin/posts/5"), (post.GetProperty("status").GetString(), post.GetProperty("url").GetString()));
        }
    }

    [Fact]
    public async Task unknown_name_is_answered_with_the_ones_that_exist()
    {
        GivenSite();

        Assert.Contains("Du lịch, Công nghệ", await FailAsync("posts_search", new() { ["category"] = "nấu ăn" }));
        Assert.Contains("keyword or at least one filter", await FailAsync("posts_search", []));
        Assert.Empty(host.Post.ListRequests);
    }

    [Theory]
    [InlineData("most_commented", "all")]
    [InlineData("comments", "year")]
    public async Task unsupported_choice_lists_the_allowed_ones(string metric, string period) =>
        Assert.Contains("must be one of", await FailAsync("posts_most_discussed", new() { ["metric"] = metric, ["period"] = period }));

    [Fact]
    public async Task most_saved_posts_use_the_saves_ranking()
    {
        host.Post.Ranked = [new RankedPost { Title = "Saved", Slug = "saved", ViewCount = 12 }];

        var result = await CallAsync("posts_most_discussed", new() { ["metric"] = "saves", ["period"] = "all" });

        Assert.Equal(("saves", "all"), (host.Post.RankingRequests[0].Metric, host.Post.RankingRequests[0].Period));
        Assert.Equal("12 lượt lưu", result.GetProperty("references")[0].GetProperty("detail").GetString());
    }

    [Theory]
    [InlineData("toi-uu-postgresql")]
    [InlineData("https://blog.example/posts/toi-uu-postgresql?ref=1")]
    [InlineData("toi uu postgresql")]
    [InlineData("Tối ưu PostgreSQL")]
    public async Task post_is_found_by_title_slug_or_link(string typed)
    {
        GivenSite();

        var result = await CallAsync("posts_detail", new() { ["post"] = typed });

        var post = result.GetProperty("data")[0];
        Assert.Equal("Tối ưu truy vấn PostgreSQL", post.GetProperty("title").GetString());
        Assert.Equal("Nguyễn Minh Anh 1", post.GetProperty("author").GetString());
        Assert.Equal("Dùng index trước. Xem docs & đo lại.", post.GetProperty("content").GetString());
        Assert.Equal(4, post.GetProperty("comments").GetInt64());
        Assert.Equal("/posts/toi-uu-postgresql", result.GetProperty("references")[0].GetProperty("url").GetString());
    }

    [Theory]
    [InlineData("posts_comments", "ListComments")]
    [InlineData("admin_comments", "ListAdminComments")]
    public async Task comments_without_a_stored_name_use_the_writers_profile(string tool, string method)
    {
        GivenSite();
        host.Backend.On(method, new CommentCatalog
        {
            Comments = { new CommentDto { UserId = 3, Content = "Hay" }, new CommentDto { UserId = 3, AuthorName = "Tên cũ", Content = "Tốt" } }
        });

        var result = await CallAsync(tool, tool == "posts_comments" ? new() { ["post"] = "toi-uu-postgresql" } : [], "comments:1");

        Assert.Equal(["Nguyễn Minh Anh 1", "Tên cũ"],
            result.GetProperty("data").EnumerateArray().Select(comment => comment.GetProperty("author").GetString()));
    }

    [Fact]
    public async Task titles_are_searched_with_every_word_before_any_word()
    {
        GivenSite();

        await CallAsync("posts_detail", new() { ["post"] = "Tối ưu PostgreSQL" });
        Assert.True(Assert.Single(host.Post.ListRequests).MatchAllWords);

        host.Post.Posts = [];
        await FailAsync("posts_detail", new() { ["post"] = "Tối ưu PostgreSQL" });
        Assert.Equal([true, true, false], host.Post.ListRequests.Select(request => request.MatchAllWords));
    }

    [Fact]
    public async Task staff_may_paste_the_link_of_an_admin_page()
    {
        host.Backend.On<PostLookup>("GetPost", request => new PostDetail { Post = new PostDto { Id = request.Id, Title = "Nháp" } });
        host.Backend.On("GetReadingReport", new ReadingReport { Views = 3 });

        var result = await CallAsync("admin_readers", new() { ["post"] = "https://blog.example/admin/posts/123" }, "posts:1");

        Assert.Equal(123, host.Backend.Sent<ReadingReportQuery>().PostId);
        Assert.StartsWith("Counted only for post = Nháp.", result.GetProperty("note").GetString());
    }

    [Fact]
    public async Task newest_comments_are_requested_first()
    {
        GivenSite();

        await CallAsync("posts_comments", new() { ["post"] = "toi-uu-postgresql" });

        Assert.True(host.Backend.Sent<CommentParams>().NewestFirst);
    }

    [Fact]
    public async Task report_says_when_groups_are_missing_and_keeps_people_for_those_who_may_see_them()
    {
        host.Backend.On("GetMetricReport", new MetricReport
        {
            Total = 9, GroupCount = 35, Rows = { new MetricReportRow { Key = "1", Label = "SQL", Value = 5 } }
        });
        Dictionary<string, object?> By(string group) => new() { ["metric"] = "views", ["groupBy"] = group };

        Assert.Contains("1 largest of 35 groups", (await CallAsync("admin_report", By("tag"), "posts:1")).GetProperty("note").GetString());
        Assert.Contains("users", await FailAsync("admin_report", By("author"), "posts:1"));
        await CallAsync("admin_report", By("author"), "posts:1", "users:1");
    }

    [Fact]
    public async Task unknown_post_is_an_error_not_an_empty_answer() =>
        Assert.Contains("No post matches", await FailAsync("posts_detail", new() { ["post"] = "không có bài này" }));

    [Fact]
    public async Task topics_are_counted_and_linked()
    {
        GivenSite();

        var categories = await CallAsync("topics_list", []);
        var series = await CallAsync("topics_list", new() { ["kind"] = "series" });

        Assert.Equal(("Công nghệ", 20), (categories.GetProperty("data")[0].GetProperty("name").GetString(),
            categories.GetProperty("data")[0].GetProperty("posts").GetInt64()));
        Assert.Equal("/categories/cong-nghe", categories.GetProperty("references")[0].GetProperty("url").GetString());
        Assert.Equal(2, categories.GetProperty("total").GetInt64());
        // The site has no page for a series.
        Assert.Equal(0, series.GetProperty("references").GetArrayLength());
    }

    [Theory]
    [InlineData("posts", "Nguyễn Minh Anh 1")]
    [InlineData("views", "Trần Nam")]
    [InlineData("followers", "Trần Nam")]
    public async Task authors_are_ranked(string sort, string first)
    {
        GivenSite();

        var result = await CallAsync("authors_list", new() { ["sort"] = sort });

        Assert.Equal(first, result.GetProperty("data")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task help_topics_offered_to_the_model_all_have_an_article()
    {
        string[] Offered(string method) => typeof(HelpTools).GetMethod(method)!.GetParameters()[0]
            .GetCustomAttribute<AllowedValuesAttribute>()!.Values.Cast<string>().Order().ToArray();

        Assert.Equal(HelpArticles.All.Values.Where(item => item.IsPublic).Select(item => item.Topic).Order(), Offered("SiteHelp"));
        Assert.Equal(HelpArticles.All.Values.Where(item => !item.IsPublic).Select(item => item.Topic).Order(), Offered("AdminHelp"));
        Assert.All(HelpArticles.All.Values, article =>
        {
            Assert.NotEmpty(article.TitleVi);
            Assert.NotEmpty(article.TitleEn);
            Assert.StartsWith("/", article.Url);
            Assert.InRange(article.Body.Length, 200, 6000);
            Assert.Contains(article.Topic, typeof(HelpTools).GetMethod(article.IsPublic ? "SiteHelp" : "AdminHelp")!.GetParameters()[0]
                .GetCustomAttribute<System.ComponentModel.DescriptionAttribute>()!.Description);
        });
        var guide = await CallAsync("site_help", new() { ["topic"] = "newsletter" });
        Assert.NotEmpty(guide.GetProperty("data")[0].GetProperty("text").GetString()!);
        Assert.Contains("must be one of", await FailAsync("site_help", new() { ["topic"] = "admin_users" }));
    }

    [Fact]
    public async Task own_profile_shortens_the_address_and_reads_permissions()
    {
        host.Backend.On("GetCurrentUser", new UserDetail { Id = 42, DisplayName = "Lan", Email = "lan@example.com" });

        var profile = (await CallAsync("my_profile", [], "posts:5", "media:0")).GetProperty("data")[0];

        Assert.Equal("l***@example.com", profile.GetProperty("email").GetString());
        Assert.Equal(["posts: read, update"], profile.GetProperty("permissions").EnumerateArray().Select(item => item.GetString()));
    }

    // The person is always taken from the token, so nobody can ask for somebody else's posts as "mine".
    [Fact]
    public async Task own_posts_include_drafts_only_for_staff()
    {
        host.Backend.On("ListPosts", new PostCatalog { Posts = { new PostDto { Id = 5, Title = "Nháp", Status = "draft" } } });

        var asReader = await CallAsync("my_posts", []);
        var asStaff = await CallAsync("my_posts", new() { ["status"] = "draft" }, "posts:1");

        Assert.Equal(42, Assert.Single(host.Post.ListRequests).AuthorId);
        Assert.Contains("no read permission", asReader.GetProperty("note").GetString());
        var request = host.Backend.Sent<PostParams>();
        Assert.Equal((42, "draft"), (Assert.Single(request.AuthorIds), Assert.Single(request.Statuses)));
        Assert.Equal("/admin/posts/5", asStaff.GetProperty("data")[0].GetProperty("url").GetString());
    }

    [Theory]
    [InlineData("saved")]
    [InlineData("history")]
    [InlineData("unfinished")]
    public async Task library_reads_the_right_list(string kind)
    {
        var post = new PostDto { Title = kind, Slug = kind, ReadingProgress = 40 };
        host.Backend.On(kind == "saved" ? "ListSavedPosts" : "ListReadingHistory", new PostCatalog { Posts = { post }, TotalCount = 1 });
        host.Backend.On("GetReaderDashboard", new ReaderDashboardSummary
        {
            UnfinishedPosts = { new ReaderActivity { Title = "unfinished", Slug = "u", ReadingProgress = 40 } }
        });

        var result = await CallAsync("my_library", new() { ["kind"] = kind }, []);

        Assert.Equal(kind, result.GetProperty("data")[0].GetProperty("title").GetString());
    }

    [Fact]
    public async Task report_translates_names_and_vietnam_days()
    {
        GivenSite();
        host.Backend.On("GetMetricReport", new MetricReport
        {
            Total = 12,
            Rows = { new MetricReportRow { Key = "2026-12-01", Label = "2026-12-01", Value = 12 } }
        });

        var result = await CallAsync("admin_report", new()
        {
            ["metric"] = "views", ["groupBy"] = "day", ["from"] = "2026-12-01", ["to"] = "2026-12-31",
            ["author"] = "minh anh", ["category"] = "cong nghe"
        }, "posts:1");

        var query = host.Backend.Sent<MetricReportQuery>();
        Assert.Equal((3, 1), (query.AuthorId, query.CategoryId));
        Assert.Equal(new DateTime(2026, 11, 30, 17, 0, 0, DateTimeKind.Utc), query.From.ToDateTime());
        Assert.Equal(new DateTime(2026, 12, 31, 17, 0, 0, DateTimeKind.Utc), query.To.ToDateTime().AddMicroseconds(1));
        Assert.Equal(12, result.GetProperty("total").GetInt64());
    }

    [Theory]
    [InlineData("comments", "comments")]
    [InlineData("users_registered", "users")]
    [InlineData("short_link_clicks", "short_links")]
    [InlineData("short_links_created", "short_links")]
    [InlineData("media_bytes", "media")]
    [InlineData("broadcasts", "notifications")]
    public async Task missing_permission_is_named_instead_of_answering_zero(string metric, string module)
    {
        Assert.Contains($"read permission on {module}", await FailAsync("admin_report", new() { ["metric"] = metric }, "posts:1"));
        Assert.Equal(0, host.Backend.CountOf<MetricReportQuery>());
    }

    [Theory]
    [InlineData("media", "media")]
    [InlineData("users", "users")]
    [InlineData("subscribers", "notifications")]
    [InlineData("broadcasts", "notifications")]
    [InlineData("short_links", "short_links")]
    public async Task dashboard_area_needs_its_permission(string area, string module) =>
        Assert.Contains($"read permission on {module}", await FailAsync("admin_dashboard", new() { ["area"] = area }, "posts:1"));

    [Fact]
    public async Task dashboard_leaves_out_what_the_person_may_not_read()
    {
        host.Backend.On("GetAdminContentDashboard", new AdminContentDashboard { CanReadComments = true, PendingComments = 3 });

        var figures = (await CallAsync("admin_dashboard", [], "comments:1")).GetProperty("data").EnumerateArray()
            .Select(item => (item.GetProperty("group").GetString(), item.GetProperty("name").GetString(), item.GetProperty("value").GetDouble())).ToList();

        Assert.Contains(("comments", "pending", 3), figures);
        Assert.DoesNotContain(figures, figure => figure.Item1 == "posts");
    }

    [Fact]
    public async Task service_failures_are_worded_for_the_person()
    {
        host.Backend.On("ListPosts", new PostCatalog { Result = Failed(403, "internal detail") });
        Assert.Contains("does not have the permission", await FailAsync("admin_posts", [], "posts:1"));
        host.Backend.On("ListPosts", new PostCatalog { Result = Failed(500, "db-host down") });
        Assert.EndsWith("Post data is unavailable right now.", await FailAsync("admin_posts", [], "posts:1"));
        host.Backend.On("GetMetricReport", new MetricReport { Result = Failed(400, "The start is in the future.") });
        Assert.EndsWith("The start is in the future.", await FailAsync("admin_report", new() { ["metric"] = "views" }, "posts:1"));
        Assert.Contains("must be a date", await FailAsync("admin_report", new() { ["metric"] = "views", ["from"] = "hôm qua" }, "posts:1"));
    }

    [Fact]
    public async Task unpublished_text_stays_inside()
    {
        host.Backend.On("ListPosts", new PostCatalog
        {
            Posts = { new PostDto { Title = "Nháp", Status = "draft", Content = "unpublished-secret", Summary = "Tóm tắt" } }
        });

        var result = await CallAsync("admin_posts", new() { ["status"] = "draft" }, "posts:1");

        Assert.Contains("Tóm tắt", result.GetProperty("data")[0].GetProperty("summary").GetString());
        Assert.DoesNotContain("unpublished-secret", result.ToString());
    }

    [Fact]
    public async Task account_is_found_by_address_without_returning_it()
    {
        host.Backend.On("GetUsers", new UserCatalog
        {
            Users = { new UserProfileMessage { Id = 8, DisplayName = "Lan", Username = "lan", Email = "lan@example.com" } }
        });
        host.Backend.On("GetUser", new UserDetail { Id = 8, DisplayName = "Lan", Email = "lan@example.com", LastLoginAt = "2026-12-30T20:00:00Z" });

        var withoutRoles = await CallAsync("admin_user_detail", new() { ["user"] = "lan@example.com" }, "users:1");
        host.Backend.On("GetUserPermissions", new ModulePermissions
        {
            Modules = { new ModulePermissionMessage { ModuleCode = "posts", Actions = { new ActionPermissionMessage { ActionCode = "read", PermissionMask = 1 } } } }
        });
        var withRoles = await CallAsync("admin_user_detail", new() { ["user"] = "lan" }, "users:1", "roles:1");

        Assert.Equal("2026-12-31T03:00:00+07:00", withoutRoles.GetProperty("data")[0].GetProperty("lastSignInAt").GetString());
        Assert.Equal(JsonValueKind.Null, withoutRoles.GetProperty("data")[0].GetProperty("permissions").ValueKind);
        Assert.Equal("posts: read", withRoles.GetProperty("data")[0].GetProperty("permissions")[0].GetString());
        Assert.DoesNotContain("lan@example.com", withoutRoles.ToString());
    }

    [Fact]
    public async Task broadcast_report_counts_people()
    {
        host.Backend.On("ListBroadcasts", new BroadcastCatalog { Broadcasts = { new BroadcastRecord { Id = "7", Subject = "Tin tuần" } } });
        host.Backend.On("GetBroadcast", new BroadcastDetail { Broadcast = new BroadcastRecord { Id = "7", Subject = "Tin tuần" }, Content = "<p>Chào</p>" });
        host.Backend.On("GetBroadcastTracking", new BroadcastTrackingReport
        {
            Recipients =
            {
                new TrackedRecipient { WebTracking = true, Opens = 5, Clicks = 2, Rating = 5 },
                new TrackedRecipient { WebTracking = true, Opens = 1, Rating = 4, Feedback = "Gọi 0912 345 678 nhé" },
                new TrackedRecipient { WebTracking = true }
            },
            Links = { new TrackedLink { Url = "https://a.example/b?token=secret", Visitors = 1, Clicks = 2 } }
        });

        var report = (await CallAsync("admin_broadcast_detail", [], "notifications:1")).GetProperty("data")[0];

        Assert.Equal((3, 2, 1), (report.GetProperty("trackedRecipients").GetInt32(), report.GetProperty("opened").GetInt32(), report.GetProperty("clicked").GetInt32()));
        Assert.Equal(4.5, report.GetProperty("averageRating").GetDouble());
        Assert.Equal("Gọi [hidden] nhé", report.GetProperty("feedback")[0].GetString());
        Assert.Equal("https://a.example/b", report.GetProperty("links")[0].GetProperty("url").GetString());
    }

    [Fact]
    public async Task secret_settings_are_hidden()
    {
        host.Backend.On("GetSettings", new SettingCatalog
        {
            Settings =
            {
                new SettingMessage { Key = "mail.api_key", Value = "abc" },
                new SettingMessage { Key = "content.registration_enabled", Value = "true" }
            }
        });

        var values = (await CallAsync("admin_settings", [], "settings:1")).GetProperty("data").EnumerateArray()
            .Select(item => item.GetProperty("value").GetString());

        Assert.Equal(["[hidden]", "true"], values);
    }

    [Theory]
    [InlineData(HealthCheckResponse.Types.ServingStatus.Serving, "healthy")]
    [InlineData(HealthCheckResponse.Types.ServingStatus.NotServing, "unhealthy")]
    public async Task health_covers_every_service(HealthCheckResponse.Types.ServingStatus status, string expected)
    {
        host.Backend.On("Check", new HealthCheckResponse { Status = status });

        var services = (await CallAsync("admin_system_health", [], "settings:1")).GetProperty("data").EnumerateArray().ToList();

        Assert.Equal(SystemTools.CheckedServices, services.Select(item => item.GetProperty("service").GetString()));
        Assert.All(services, item => Assert.Equal(expected, item.GetProperty("status").GetString()));
    }

    [Theory]
    [InlineData("Liên hệ an.nguyen+1@mail.example.vn nha", "Liên hệ [hidden] nha")]
    [InlineData("Gọi +84 912.345.678 hoặc 0912345678", "Gọi [hidden] hoặc [hidden]")]
    [InlineData("Nhóm https://t.me/abc_xyz", "Nhóm [hidden]")]
    [InlineData("Gọi 024 3825 1234 hay (0912) 345 678", "Gọi [hidden] hay [hidden]")]
    [InlineData("SĐT0912345678, sdt_0912345678.jpg", "SĐT[hidden], sdt_[hidden].jpg")]
    [InlineData("+84 (0)912 345 678 / +1 415 555 2671 / 84912345678", "[hidden] / [hidden] / [hidden]")]
    [InlineData("Nhắn tele @duong_dev nhé", "Nhắn tele [hidden] nhé")]
    [InlineData("Giá 84.500.000.000 đồng, 1 000 000 000 000, ngày 01/01/2027 08:30", "Giá 84.500.000.000 đồng, 1 000 000 000 000, ngày 01/01/2027 08:30")]
    [InlineData("Năm 2026 có 1234567890123 lượt, bản 10.0.3", "Năm 2026 có 1234567890123 lượt, bản 10.0.3")]
    public void contact_details_are_removed_from_free_text(string text, string expected) =>
        Assert.Equal(expected, PersonalData.Redact(text));

    [Fact]
    public async Task an_address_cut_by_the_length_limit_is_still_hidden()
    {
        GivenSite();
        host.Backend.On("GetPublicPost", new PostDetail
        {
            Post = new PostDto { Id = 11, Title = "Dài", Slug = "dai", Content = new string('a', 5990) + " lan.nguyen@example.com @media" }
        });

        var content = (await CallAsync("posts_detail", new() { ["post"] = "dai" })).GetProperty("data")[0].GetProperty("content").GetString()!;

        Assert.DoesNotContain("lan", content);
    }

    // Every text a service can return is filled with contact details. None of them may reach the AI provider.
    [Fact]
    public async Task no_tool_returns_contact_details()
    {
        host.Backend.Fill = message => Poison(message, 0);
        await using var client = await host.ConnectAsync(host_assistant.CreateToken(host_assistant.AllPermissions));
        var tools = (await client.ListToolsAsync()).Where(tool => tool.Name != "test_secret").ToList();
        var leaks = new List<string>();

        foreach (var tool in tools)
        foreach (var arguments in ArgumentsOf(tool))
        {
            var result = await client.CallToolAsync(tool.Name, arguments);
            // The card of a change goes to the person asking and not to the AI.
            var text = WithoutAction(JsonSerializer.Serialize(result.StructuredContent)) +
                string.Concat(result.Content.OfType<TextContentBlock>().Select(block => WithoutAction(block.Text)));
            Assert.False(result.IsError ?? false, $"{tool.Name}: {text}");
            // "@word" stays in published posts, where it is usually code.
            leaks.AddRange(PoisonMarkers.Where(marker => tool.Name != "posts_detail" || marker != "lan_secret").Where(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase)).Select(marker => $"{tool.Name}: {marker} in {text}"));
        }

        Assert.True(tools.Count > 55);
        Assert.True(leaks.Count == 0, string.Join('\n', leaks));
    }

    private static string WithoutAction(string text)
    {
        if (!text.StartsWith('{')) return text;
        var content = JsonNode.Parse(text)!.AsObject();
        content.Remove("action");
        return content.ToJsonString();
    }

    private const string PoisonText = "Lan lan.private@example.com 0912345678 024 3825 1234 @lan_secret https://t.me/lanprivate";
    private static readonly string[] PoisonMarkers =
        ["lan.private", "0912345678", "3825 1234", "lan_secret", "lanprivate", "private-identity", "unpublished-secret"];

    private static readonly string[] IdentityFields =
        ["telegram_username", "first_name", "last_name", "address", "user_name", "author_email"];

    internal static void Poison(IMessage message, int depth)
    {
        foreach (var field in message.Descriptor.Fields.InFieldNumberOrder())
        {
            if (field.Name is "result" or "before" or "after" || field.IsMap) continue;
            object? value = field.FieldType switch
            {
                FieldType.String => IdentityFields.Contains(field.Name) ? "private-identity"
                    // Titles and topic names are written by staff for the public.
                    : field.Name is "slug" or "id" or "status" or "code" or "module_code" or "key" or "channel" or "title" or "name"
                        or "description" or "post_title" or "category_name" or "parent_name"
                        // Fixed values of the system, not something a person typed.
                        or "post_slug" or "date" or "format" or "job_type" or "resource_type" or "mime_type" or "content_type" or "type"
                        or "language_code" or "module" or "module_name" or "action_name" or "action_code" or "permissions" or "label" ? "x"
                    : field.Name == "email" ? "lan.private@example.com"
                    : field.Name.EndsWith("_at", StringComparison.Ordinal) ? "2026-12-31T00:00:00Z" : PoisonText,
                FieldType.Int64 when field.Name != "parent_id" => 1L,
                FieldType.Int32 => 1,
                FieldType.Bool => true,
                FieldType.Message when depth < 4 && field.MessageType.File.Package != "google.protobuf" => Nested(field.MessageType, depth),
                _ => null
            };
            if (value == null) continue;
            if (field.IsRepeated) ((System.Collections.IList)field.Accessor.GetValue(message)).Add(value);
            else field.Accessor.SetValue(message, value);
        }
        // Site-wide settings are public on purpose; the others are not.
        if (message is SettingMessage setting) setting.IsPublic = false;
        if (message is RoleProfileMessage role) role.IsSystem = false;
        if (message is BroadcastRecord broadcast) broadcast.Status = "completed";
    }

    private static IMessage Nested(MessageDescriptor descriptor, int depth)
    {
        var message = (IMessage)Activator.CreateInstance(descriptor.ClrType)!;
        Poison(message, depth + 1);
        return message;
    }

    /// <summary>Calls a tool once for every choice of its first parameter with fixed choices.</summary>
    private static IEnumerable<Dictionary<string, object?>> ArgumentsOf(McpClientTool tool)
    {
        if (tool.Name == "site_info") yield break;
        if (ActionSamples.All.FirstOrDefault(sample => sample.Tool == tool.Name) is { } action)
        {
            yield return action.Arguments;
            yield break;
        }
        var arguments = new Dictionary<string, object?>();
        string? choiceName = null;
        List<string> choices = [];
        foreach (var property in tool.JsonSchema.GetProperty("properties").EnumerateObject())
        {
            if (property.Value.TryGetProperty("enum", out var values) && choiceName == null)
                (choiceName, choices) = (property.Name, values.EnumerateArray().Select(value => value.GetString()!).ToList());
            else if (property.Name is "post" or "author" or "user" or "role" or "broadcast" or "category" or "keyword")
                arguments[property.Name] = property.Name is "keyword" or "category" or "post" or "role" or "broadcast" ? "x" : "Lan";
        }
        // Filters by author and category only exist for some metrics.
        if (tool.Name == "admin_report") arguments.Clear();
        if (tool.Name == "admin_short_link_stats") arguments["code"] = "x";
        if (choiceName == null) yield return arguments;
        foreach (var choice in choices) yield return new(arguments) { [choiceName!] = choice };
    }

    private void GivenSite()
    {
        host.Backend.On("GetContentOverview", new ContentOverviewSummary
        {
            TotalAuthors = 2,
            Categories =
            {
                new PublicCategoryStatistic { Id = 2, Name = "Du lịch", Slug = "du-lich", PostCount = 5 },
                new PublicCategoryStatistic { Id = 1, Name = "Công nghệ", Slug = "cong-nghe", PostCount = 20 }
            },
            Tags =
            {
                new PublicTagStatistic { Id = 1, Name = "C++", Slug = "cpp" },
                new PublicTagStatistic { Id = 2, Name = "C#", Slug = "csharp" }
            },
            Authors =
            {
                new PublicAuthorStatistic { AuthorId = 3, PostCount = 9, ViewCount = 10 },
                new PublicAuthorStatistic { AuthorId = 4, PostCount = 2, ViewCount = 99 }
            }
        });
        host.Backend.On("GetSeriesCatalog", new SeriesCatalog { Series = { new SeriesProfileMessage { Id = 9, Title = "Docker từ đầu", Slug = "docker" } } });
        host.Backend.On<PublicUserQuery>("ListPublicUsers", request => new PublicUserCatalog
        {
            Users =
            {
                new[]
                {
                    new PublicUserProfileMessage { Id = 3, DisplayName = "Nguyễn Minh Anh 1", Username = "demo.author01", FollowerCount = 1 },
                    new PublicUserProfileMessage { Id = 4, DisplayName = "Trần Nam", Username = "tran.nam", FollowerCount = 50 }
                }.Where(user => request.Ids.Count == 0 || request.Ids.Contains(user.Id))
            }
        });
        var post = new PostDto
        {
            Id = 11, AuthorId = 3, Title = "Tối ưu truy vấn PostgreSQL", Slug = "toi-uu-postgresql", Status = "published",
            Content = "<p>Dùng <b>index</b> trước.</p>\n![ảnh](/a.png) Xem [docs](https://x.example) &amp; đo lại."
        };
        host.Post.Posts = [new PostDto { Id = 12, Title = "Redis cơ bản", Slug = "redis" }, post];
        host.Backend.On<PostLookup>("GetPublicPost", request => request.Id == post.Id || request.Slug == post.Slug
            ? new PostDetail { Post = post }
            : new PostDetail { Result = Failed(404, "Published post not found") });
        host.Backend.On("ListComments", new CommentCatalog { TotalCount = 4 });
    }

    private static ResponseResult Failed(int statusCode, string message) => new()
    {
        Success = false,
        StatusCode = statusCode,
        Errors = { new ResponseError { Message = message } }
    };

    [Fact]
    public async Task short_link_reports_support_code_campaign_and_period_and_link_to_the_details()
    {
        host.Backend.On("GetMetricReport", new MetricReport
        {
            Total = 7, GroupCount = 1, Rows = { new MetricReportRow { Key = "spring", Label = "spring", Value = 7 } }
        });
        var data = await CallAsync("admin_report", new()
        {
            ["metric"] = "short_link_clicks", ["shortLinkCode"] = "sale", ["groupBy"] = "campaign",
            ["from"] = "2026-12-01", ["to"] = "2026-12-31"
        }, "short_links:1");
        var query = host.Backend.Sent<MetricReportQuery>();
        Assert.Equal(("sale", "campaign"), (query.ShortLinkCode, query.GroupBy));
        Assert.Contains("/admin/reports/short-links", data.ToString());

        host.Backend.On("GetAdminShortLinkDashboard", new AdminShortLinkDashboard
        {
            TotalLinks = 2, OpensInPeriod = 7, TopLinks = { new MetricReportRow { Label = "/s/sale", Value = 7 } }
        });
        var dashboard = await CallAsync("admin_dashboard", new() { ["area"] = "short_links", ["days"] = 7 }, "short_links:1");
        Assert.Equal(7, host.Backend.Sent<AdminShortLinkDashboardQuery>().Days);
        Assert.Contains("/s/sale", dashboard.ToString());
    }

    private async Task<JsonElement> CallAsync(string tool, Dictionary<string, object?> arguments, params string[] permissions)
    {
        var result = await CallRawAsync(tool, arguments, permissions);
        Assert.False(result.IsError ?? false, JsonSerializer.Serialize(result.Content));
        return JsonSerializer.SerializeToElement(result.StructuredContent);
    }

    private async Task<string> FailAsync(string tool, Dictionary<string, object?> arguments, params string[] permissions)
    {
        var result = await CallRawAsync(tool, arguments, permissions);
        Assert.True(result.IsError);
        return string.Concat(result.Content.OfType<TextContentBlock>().Select(block => block.Text));
    }

    private async Task<CallToolResult> CallRawAsync(string tool, Dictionary<string, object?> arguments, string[] permissions)
    {
        await using var client = await host.ConnectAsync(host_assistant.CreateToken(permissions));
        return await client.CallToolAsync(tool, arguments);
    }
}
