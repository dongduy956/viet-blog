using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Assistant.Application.Tools.Admin;
using Contracts.Protos.Auth;
using Contracts.Protos.Jobs;
using Contracts.Protos.Media;
using Grpc.Core;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Actions;

public sealed record UpdateSetting(string Key, string Value);

public sealed record DeleteFiles(long[] Ids);

public sealed record StartExport(string Kind, string Format, string Search, string State, string? From, string? To,
    string? TargetType = null, string? Origin = null, bool? HasPassword = null);

[McpServerToolType]
public sealed class SystemActions(
    AuthGrpcService.AuthGrpcServiceClient auth,
    MediaGrpcService.MediaGrpcServiceClient media,
    JobGrpcService.JobGrpcServiceClient jobs,
    ToolContext context) : IActionHandler<UpdateSetting>, IActionHandler<DeleteFiles>, IActionHandler<StartExport>
{
    private const int MaxFiles = 20;

    [McpServerTool(Name = "admin_settings_update", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("settings", 4)]
    [Description("Changes one site setting: site name, tagline, description, contact addresses, social network links, whether registration is open " +
        "(\"tắt đăng ký\", \"mở đăng ký\"), whether readers can comment and whether comments need approval first (\"tắt bình luận\", " +
        "\"bật duyệt bình luận\"), SEO title and description, search engine indexing, or the monthly reading goal.")]
    public async Task<ToolResult<string>> UpdateSettingAsync(
        [Description("Key of the setting: site.name, site.tagline, site.description, site.contact_email, site.editorial_email, " +
            "site.security_email, social.facebook_url (also instagram, youtube, tiktok, linkedin), content.registration_enabled, " +
            "content.comments_enabled, content.comments_require_approval, seo.default_title, seo.default_description, " +
            "seo.indexing_enabled, reader.monthly_goal, or another key from admin_settings")]
        string key,
        [Description("The new value. true or false for settings that are on or off.")] string value,
        CancellationToken cancellationToken = default)
    {
        var setting = await SettingAsync(key, cancellationToken) ?? throw new McpException(
            $"There is no setting {PersonalData.Redact(key)}. Look up the keys with admin_settings.");
        var text = value.Trim();
        if (setting.ValueType == "boolean")
            text = bool.TryParse(text, out var on) ? (on ? "true" : "false") : throw new McpException("value must be true or false for this setting.");
        if (setting.ValueType == "number" && !decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
            throw new McpException("value must be a number for this setting.");
        var label = setting.Description.Length > 0 ? setting.Description : setting.Key;
        return Proposal.Of(
            context.Pick($"Đổi cài đặt: {label}", $"Change setting: {label}"),
            [
                Proposal.Line(context.Pick("Mã", "Key"), setting.Key),
                Proposal.Line(context.Pick("Hiện tại", "Now"), SystemTools.IsSecret(setting.Key) ? "•••" : Show(setting, setting.Value)),
                Proposal.Line(context.Pick("Đổi thành", "New value"), text.Length == 0 ? context.Pick("(để trống)", "(empty)") : Show(setting, text))
            ],
            new UpdateSetting(setting.Key, text));
    }

    [McpServerTool(Name = "admin_media_delete", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("media", 8)]
    [Description("Deletes uploaded files from the media library for good. Use when staff ask for it: \"xóa ảnh\", \"xóa file\". Find the file names " +
        "with admin_media first when they describe the files.")]
    public async Task<ToolResult<string>> DeleteFilesAsync(
        [Description("File names, 1 to 20")] string[] files,
        CancellationToken cancellationToken = default)
    {
        if (files.Length is 0 or > MaxFiles) throw new McpException($"files must hold 1 to {MaxFiles} names.");
        var found = new List<MediaFileMessage>();
        foreach (var file in files)
        {
            var catalog = await ToolCall.RunAsync(media.GetFilesCatalogAsync(
                new FileParams { Search = file.Trim(), Limit = 50 }, cancellationToken: cancellationToken));
            found.Add(NameMatch.Certain(catalog.Files, file, "file", NameOf) ?? throw NameMatch.NotFound("file", file, catalog.Files.Select(NameOf), certain: true));
        }
        found = found.DistinctBy(file => file.Id).ToList();
        return Proposal.Of(
            found.Count == 1 ? context.Pick($"Xóa file: {NameOf(found[0])}", $"Delete file: {NameOf(found[0])}")
                : context.Pick($"Xóa {found.Count} file", $"Delete {found.Count} files"),
            [
                .. found.Select(file => $"{NameOf(file)} ({file.MimeType}, {VietnamTime.Parse(file.CreatedAt):dd/MM/yyyy})"),
                context.Pick("Bài viết đang dùng file này sẽ mất ảnh. Không khôi phục được.",
                    "Posts that use the file lose the image. This cannot be undone.")
            ],
            new DeleteFiles(found.Select(file => file.Id).ToArray()), dangerous: true);
    }

    [McpServerTool(Name = "admin_export_start", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("users|roles|posts|comments|categories|series|tags|notifications|short_links", 1)]
    [Description("Starts an export of a list to an Excel or CSV file. Use for \"xuất danh sách người dùng ra Excel\", \"tải bài viết về CSV\". For " +
        "the progress of an export use admin_jobs.")]
    public Task<ToolResult<string>> ExportAsync(
        [Description("What to export. newsletter and telegram are the subscribers.")]
        [AllowedValues("users", "roles", "posts", "comments", "categories", "tags", "series", "newsletter", "telegram", "broadcasts", "short_links")]
        string kind,
        [Description("xlsx = Excel, or csv")]
        [AllowedValues("xlsx", "csv")]
        string format = "xlsx",
        [Description("Only rows with this status. posts: draft, published, archived. comments: pending, approved, spam, rejected. " +
            "short_links: active, disabled, expired. broadcasts: pending, processing, completed, failed. Everything else: active or inactive.")]
        string? state = null,
        [Description("Only rows containing this text. Not for broadcasts.")] string? search = null,
        [Description(ToolInput.FromDescription)] string? from = null,
        [Description(ToolInput.ToDescription)] string? to = null,
        [Description("Short links only. url, post or author.")] string? targetType = null,
        [Description("Short links only. admin or share.")] string? origin = null,
        [Description("Short links only. Require or exclude password protection.")] bool? hasPassword = null)
    {
        if (kind == "short_links")
        {
            if (from != null || to != null) throw new McpException("Short link exports do not support date filters.");
            if (targetType != null) ToolInput.OneOf(targetType, "targetType", "url", "post", "author");
            if (origin != null) ToolInput.OneOf(origin, "origin", "admin", "share");
        }
        else if (targetType != null || origin != null || hasPassword != null)
            throw new McpException("targetType, origin and hasPassword are only for short links.");
        ToolInput.OneOf(format, "format", "xlsx", "csv");
        var name = KindName(ToolInput.OneOf(kind, "kind",
            "users", "roles", "posts", "comments", "categories", "tags", "series", "newsletter", "telegram", "broadcasts", "short_links"));
        context.Require(kind is "newsletter" or "telegram" or "broadcasts" ? "notifications" : kind, 1);
        if (!string.IsNullOrWhiteSpace(state))
            ToolInput.OneOf(state, "state", kind switch
            {
                "posts" => ["draft", "published", "archived"],
                "comments" => ["pending", "approved", "spam", "rejected"],
                "short_links" => ["active", "disabled", "expired"],
                "broadcasts" => ["pending", "processing", "completed", "failed", "cancelled"],
                _ => ["active", "inactive"]
            });
        if (kind == "broadcasts" && !string.IsNullOrWhiteSpace(search))
            throw new McpException("An export of broadcasts cannot be limited by text. Leave search out, or use state or dates.");
        _ = (ToolInput.From(from), ToolInput.To(to));
        return Task.FromResult(Proposal.Of(
            context.Pick($"Xuất {name} ra file {format.ToUpperInvariant()}", $"Export {name} to {format.ToUpperInvariant()}"),
            [
                Proposal.Line(context.Pick("Trạng thái", "Status"), state),
                Proposal.Line(context.Pick("Chứa", "Containing"), search?.Trim()),
                Proposal.Line(context.Pick("Loại đích", "Target type"), targetType),
                Proposal.Line(context.Pick("Nguồn tạo", "Origin"), origin),
                Proposal.Line(context.Pick("Có mật khẩu", "Password protected"), hasPassword?.ToString()),
                Proposal.Line(context.Pick("Từ ngày", "From"), from),
                Proposal.Line(context.Pick("Đến ngày", "To"), to)
            ],
            new StartExport(kind, format, search?.Trim() ?? string.Empty, state ?? string.Empty, from, to, targetType, origin, hasPassword)));
    }

    public async Task<ActionOutcome> RunAsync(UpdateSetting command, CancellationToken cancellationToken)
    {
        // Type, description and visibility are saved together with the value, so they are sent back as they are now.
        var setting = await SettingAsync(command.Key, cancellationToken) ?? throw new McpException(
            context.Pick("Cài đặt này không còn nữa.", "This setting no longer exists."));
        await ToolCall.RunAsync(auth.UpdateSettingsAsync(new SettingUpdate
        {
            Settings =
            {
                new UpdateSettingItem
                {
                    Key = setting.Key, Value = command.Value, ValueType = setting.ValueType, Description = setting.Description,
                    IsPublic = setting.IsPublic
                }
            }
        }, cancellationToken: cancellationToken));
        return new(context.Pick("Đã lưu cài đặt.", "The setting is saved."),
            new ToolReference(context.Pick("Cài đặt chung", "General settings"), "/admin/settings/general", string.Empty));
    }

    public async Task<ActionOutcome> RunAsync(DeleteFiles command, CancellationToken cancellationToken)
    {
        var page = new ToolReference(context.Pick("Thư viện media", "Media library"), "/admin/media", string.Empty);
        var (done, problem) = await ActionRunner.EachAsync(command.Ids, context.Culture, id =>
            ToolCall.RunAsync(media.DeleteFileAsync(new FileLookup { Id = id }, cancellationToken: cancellationToken)));
        if (problem != null)
            return new(context.Pick(
                $"Mới xóa được {done}/{command.Ids.Length} file, tính từ file đầu tiên trên thẻ. File tiếp theo bị lỗi: {problem}",
                $"Deleted only the first {done} of {command.Ids.Length} files on the card. The next one failed: {problem}"), page, Partial: true);
        return new(context.Pick($"Đã xóa {command.Ids.Length} file.",
            $"Deleted {command.Ids.Length} {(command.Ids.Length == 1 ? "file" : "files")}."), page);
    }

    public async Task<ActionOutcome> RunAsync(StartExport command, CancellationToken cancellationToken)
    {
        var (search, format, from, to) = (command.Search, command.Format, ToolInput.From(command.From), ToolInput.To(command.To));
        bool? active = command.State.Length == 0 ? null : command.State == "active";
        await ToolCall.RunAsync(Start());
        return new(context.Pick(
            $"Đang xuất {KindName(command.Kind)}. Khi xong, file nằm trong chuông thông báo ở góc trên trang quản trị.",
            $"Exporting {KindName(command.Kind)}. When it is ready, the file is under the bell at the top of the admin area."),
            new ToolReference(context.Pick("Trang quản trị", "Admin area"), "/admin", string.Empty));

        AsyncUnaryCall<JobRecord> Start()
        {
            switch (command.Kind)
            {
                case "short_links":
                    context.Require("short_links", 1);
                    var links = new ShortLinkExportParams
                    {
                        Search = search, Format = format, Status = command.State,
                        TargetType = command.TargetType ?? "", Origin = command.Origin ?? ""
                    };
                    if (command.HasPassword.HasValue) links.HasPassword = command.HasPassword.Value;
                    return jobs.CreateShortLinkExportAsync(links, cancellationToken: cancellationToken);
                case "users":
                    var userFilter = new UserExportParams { Search = search, Format = format, CreatedAtFrom = from, CreatedAtTo = to };
                    if (active is { } userActive) userFilter.IsActive = userActive;
                    return jobs.CreateUserExportAsync(userFilter, cancellationToken: cancellationToken);
                case "roles":
                    var roleFilter = new RoleExportParams { Search = search, Format = format, CreatedAtFrom = from, CreatedAtTo = to };
                    if (active is { } roleActive) roleFilter.IsActive = roleActive;
                    return jobs.CreateRoleExportAsync(roleFilter, cancellationToken: cancellationToken);
                case "posts":
                    var postFilter = new PostExportParams { Search = search, Format = format, CreatedAtFrom = from, CreatedAtTo = to };
                    if (command.State.Length > 0) postFilter.Statuses.Add(command.State);
                    return jobs.CreatePostExportAsync(postFilter, cancellationToken: cancellationToken);
                case "comments":
                    return jobs.CreateCommentExportAsync(new CommentExportParams
                    {
                        Search = search, Status = command.State, Format = format, CreatedAtFrom = from, CreatedAtTo = to
                    }, cancellationToken: cancellationToken);
                case "categories":
                    var categoryFilter = new CategoryExportParams { Search = search, Format = format, CreatedAtFrom = from, CreatedAtTo = to };
                    if (active is { } categoryActive) categoryFilter.IsActive = categoryActive;
                    return jobs.CreateCategoryExportAsync(categoryFilter, cancellationToken: cancellationToken);
                case "tags":
                    var tagFilter = new TagExportParams { Search = search, Format = format, CreatedAtFrom = from, CreatedAtTo = to };
                    if (active is { } tagActive) tagFilter.IsActive = tagActive;
                    return jobs.CreateTagExportAsync(tagFilter, cancellationToken: cancellationToken);
                case "series":
                    var seriesFilter = new SeriesExportParams { Search = search, Format = format, CreatedAtFrom = from, CreatedAtTo = to };
                    if (active is { } seriesActive) seriesFilter.IsActive = seriesActive;
                    return jobs.CreateSeriesExportAsync(seriesFilter, cancellationToken: cancellationToken);
                case "newsletter":
                    var mailFilter = new NewsletterSubscriptionExportParams
                        { Search = search, Format = format, SubscribedAtFrom = from, SubscribedAtTo = to };
                    if (active is { } mailActive) mailFilter.IsActive = mailActive;
                    return jobs.CreateNewsletterSubscriptionExportAsync(mailFilter, cancellationToken: cancellationToken);
                case "telegram":
                    var chatFilter = new TelegramSubscriptionExportParams
                        { Search = search, Format = format, SubscribedAtFrom = from, SubscribedAtTo = to };
                    if (active is { } chatActive) chatFilter.IsActive = chatActive;
                    return jobs.CreateTelegramSubscriptionExportAsync(chatFilter, cancellationToken: cancellationToken);
                default:
                    return jobs.CreateBroadcastExportAsync(new BroadcastExportParams
                    {
                        Status = command.State, Format = format, CreatedAtFrom = from, CreatedAtTo = to
                    }, cancellationToken: cancellationToken);
            }
        }
    }

    private async Task<SettingMessage?> SettingAsync(string key, CancellationToken cancellationToken) =>
        (await ToolCall.RunAsync(auth.GetSettingsAsync(new SettingParams(), cancellationToken: cancellationToken))).Settings
        .FirstOrDefault(setting => string.Equals(setting.Key, key.Trim(), StringComparison.OrdinalIgnoreCase));

    private string Show(SettingMessage setting, string value) => setting.ValueType != "boolean" ? Proposal.Cut(value, 500)
        : bool.TryParse(value, out var on) && on ? context.Pick("Bật", "On") : context.Pick("Tắt", "Off");

    private static string NameOf(MediaFileMessage file) => file.OriginalFileName.Length > 0 ? file.OriginalFileName : file.FileName;

    private string KindName(string kind) => kind switch
    {
        "users" => context.Pick("người dùng", "users"),
        "roles" => context.Pick("vai trò", "roles"),
        "posts" => context.Pick("bài viết", "posts"),
        "comments" => context.Pick("bình luận", "comments"),
        "categories" => context.Pick("chuyên mục", "categories"),
        "tags" => context.Pick("thẻ", "tags"),
        "series" => "series",
        "newsletter" => context.Pick("người đăng ký bản tin", "newsletter subscribers"),
        "short_links" => context.Pick("link rút gọn", "short links"),
        "telegram" => context.Pick("người đăng ký Telegram", "Telegram subscribers"),
        _ => context.Pick("tin đã gửi", "broadcasts")
    };
}
