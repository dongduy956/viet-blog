using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Assistant.Application.Tools.Admin;
using Contracts.Protos.Post;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Actions;

public sealed record LinkChanges(string? Type, long TargetId, string? Url, string? Note, string? Source, string? Medium,
    string? Campaign, string? ExpiresAt, bool? Active, string PasswordMode);
public sealed record CreateShortLink(string Code, LinkChanges Changes);
public sealed record EditShortLink(long Id, LinkChanges Changes);
public sealed record DeleteShortLinks(long[] Ids);

[McpServerToolType]
public sealed class ShortLinkActions(ShortLinkGrpcService.ShortLinkGrpcServiceClient links, SiteLookup lookup, ToolContext context)
    : IActionHandler<CreateShortLink>, IActionHandler<EditShortLink>, IActionHandler<DeleteShortLinks>
{
    private const string Target = "Public URL, published post title/slug, or author name. Specify targetType for posts or authors.";
    private const string Expiry = "Last usable date yyyy-MM-dd in Vietnam or ISO timestamp with timezone. Empty clears expiry.";

    [McpServerTool(Name = "admin_short_links_create", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("short_links", 2)]
    [Description("Create a short link (rút gọn link, tạo link ngắn, shorten URL) to a URL, post or author. Prepare confirmation immediately when the target is known. Never ask for a password. A generated password is shown once after confirmation.")]
    public async Task<ToolResult<string>> CreateAsync(
        [Description(Target)] string target,
        [Description("Kind of destination.")] [AllowedValues("url", "post", "author")] string targetType = "url",
        [Description("Optional custom code, 3-50 lowercase letters, digits or hyphens. Omit for random.")] string? code = null,
        [Description("Internal note.")] string? note = null,
        [Description("UTM traffic source.")] string? utmSource = null,
        [Description("UTM medium.")] string? utmMedium = null,
        [Description("UTM campaign name.")] string? utmCampaign = null,
        [Description(Expiry)] string? expiresAt = null,
        [Description("Enable or disable this link.")] bool active = true,
        [Description("Generate a password only at confirmation.")] bool generatePassword = false,
        CancellationToken cancellationToken = default)
    {
        target = ToolInput.Required(target, "target", 2048);
        var name = code?.Trim().ToLowerInvariant() ?? "";
        if (name.Length > 0 && !Regex.IsMatch(name, @"\A[a-z0-9][a-z0-9-]{1,48}[a-z0-9]\z"))
            throw new McpException("Choose 3-50 ASCII letters, digits or hyphens, starting and ending with a letter or digit.");
        var (fields, label) = await PrepareAsync(targetType, target, note, utmSource, utmMedium, utmCampaign,
            expiresAt, active, generatePassword ? "generate" : "keep", cancellationToken);
        return Proposal.Of(context.Pick("Tạo link rút gọn", "Create short link"),
            [name.Length == 0 ? context.Pick("Mã ngẫu nhiên", "Random code") : "/s/" + name, .. Lines(fields, label)],
            new CreateShortLink(name, fields));
    }

    [McpServerTool(Name = "admin_short_links_update", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("short_links", 4)]
    [Description("Edit one short link (đổi đích, bật/tắt link, gia hạn, đổi hoặc gỡ mật khẩu). Omit unchanged fields. Empty text clears a note, UTM or expiry. Code cannot change. Never accept a plaintext password.")]
    public async Task<ToolResult<string>> UpdateAsync(
        [Description("Exact code or /s/code URL.")] string code,
        [Description("Enable or disable this link.")] bool? active = null,
        [Description(Target)] string? target = null,
        [Description("Kind of destination.")] [AllowedValues("url", "post", "author")] string? targetType = null,
        [Description("Internal note.")] string? note = null,
        [Description("UTM traffic source.")] string? utmSource = null,
        [Description("UTM medium.")] string? utmMedium = null,
        [Description("UTM campaign name.")] string? utmCampaign = null,
        [Description(Expiry)] string? expiresAt = null,
        [Description("Keep, replace with generated password, or remove.")] [AllowedValues("keep", "generate", "remove")] string passwordMode = "keep",
        CancellationToken cancellationToken = default)
    {
        context.RequireRead("short_links");
        var item = await ShortLinkTools.FindAsync(links, code, cancellationToken);
        if (item.IsShared && (target != null || targetType != null || expiresAt != null ||
            utmSource != null || utmMedium != null || utmCampaign != null || passwordMode != "keep"))
            throw new McpException("A share-button link allows only note and active changes.");
        var (fields, label) = await PrepareAsync(targetType, target, note, utmSource, utmMedium, utmCampaign,
            expiresAt, active, passwordMode, cancellationToken);
        var lines = Lines(fields, label).ToList();
        if (lines.Count == 0) throw new McpException("Which field should change?");
        return Proposal.Of(context.Pick($"Sửa /s/{item.Code}", $"Edit /s/{item.Code}"), lines, new EditShortLink(item.Id, fields),
            dangerous: target != null || passwordMode != "keep" || active == false);
    }

    [McpServerTool(Name = "admin_short_links_delete", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("short_links", 8)]
    [Description("Delete one or more exact short links (xóa link rút gọn). Codes cannot be reused. For a temporary pause use admin_short_links_update.")]
    public async Task<ToolResult<string>> DeleteAsync(
        [Description("1 to 20 exact codes or /s/code URLs.")] string[] codes, CancellationToken cancellationToken = default)
    {
        context.RequireRead("short_links");
        if (codes.Length is < 1 or > 20) throw new McpException("Give 1 to 20 codes.");
        Dictionary<long, string> found = [];
        foreach (var code in codes)
        {
            var link = await ShortLinkTools.FindAsync(links, code, cancellationToken);
            found[link.Id] = "/s/" + link.Code;
        }
        return Proposal.Of(context.Pick($"Xóa vĩnh viễn {found.Count} link", $"Permanently delete {found.Count} short links"),
            found.Values, new DeleteShortLinks([.. found.Keys]), dangerous: true);
    }

    private async Task<(LinkChanges, string?)> PrepareAsync(string? type, string? target, string? note, string? source,
        string? medium, string? campaign, string? expiry, bool? active, string password, CancellationToken token)
    {
        ToolInput.OneOf(password, "passwordMode", "keep", "generate", "remove");
        string? label = null, url = null;
        long id = 0;
        if (type != null || target != null)
        {
            target = ToolInput.Required(target, "target", 2048);
            type ??= "url";
            switch (ToolInput.OneOf(type, "targetType", "url", "post", "author"))
            {
                case "post":
                    var post = await lookup.PostAsync(target, token, certain: true);
                    (id, label) = (post.Id, $"{post.Title} (/posts/{post.Slug})");
                    break;
                case "author":
                    var author = await lookup.AuthorAsync(target, token);
                    (id, label) = (author.Id, $"{SiteLookup.NameOf(author)} (/authors/{author.Id})");
                    break;
                default:
                    if (!target.Contains("://")) target = "https://" + target;
                    if (!Uri.TryCreate(target, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http")
                        || uri.UserInfo.Length != 0 || !uri.Host.Contains('.') || uri.IsLoopback)
                        throw new McpException("Give a public HTTP or HTTPS URL.");
                    url = label = uri.AbsoluteUri;
                    break;
            }
        }
        if (!string.IsNullOrWhiteSpace(expiry))
        {
            expiry = expiry.Trim();
            if (expiry.Length == 10)
            {
                if (expiry is "9999-12-31" or "0001-01-01") throw new McpException("Choose a supported expiry date.");
                expiry = ToolInput.To(expiry)!.ToDateTime().ToString("O");
            }
            if (!Regex.IsMatch(expiry, @"(Z|[+-]\d\d:\d\d)$") ||
                !DateTimeOffset.TryParse(expiry, CultureInfo.InvariantCulture, DateTimeStyles.None, out var end) || end <= DateTimeOffset.UtcNow)
                throw new McpException("Give a future expiry date or timestamp including its timezone.");
            expiry = end.UtcDateTime.ToString("O");
        }
        static string? Field(string? value, int max) => value == null ? null : ToolInput.Optional(value, "field", max) ?? "";
        return (new(type, id, url, Field(note, 500), Field(source, 100), Field(medium, 100), Field(campaign, 100),
            expiry?.Trim(), active, password), label);
    }

    private IEnumerable<string> Lines(LinkChanges changes, string? label)
    {
        foreach (var (name, value) in new[] {
            (context.Pick("Đích", "Target"), label), (context.Pick("Ghi chú", "Note"), changes.Note),
            ("UTM source", changes.Source), ("UTM medium", changes.Medium), ("UTM campaign", changes.Campaign),
            (context.Pick("Hết hạn", "Expires"), changes.ExpiresAt is { Length: > 0 } date
                ? DateTimeOffset.Parse(date, CultureInfo.InvariantCulture).ToOffset(TimeSpan.FromHours(7)).ToString("yyyy-MM-dd HH:mm:ss zzz") : changes.ExpiresAt)
        })
            if (value != null) yield return name + ": " + (value == "" ? context.Pick("Xóa", "Clear") : value);
        if (changes.Active is bool on) yield return on ? context.Pick("Bật link", "Enable link") : context.Pick("Tắt link", "Disable link");
        if (changes.PasswordMode == "generate") yield return context.Pick("Tạo mật khẩu mới, chỉ hiển thị một lần", "Generate a new password, shown once");
        if (changes.PasswordMode == "remove") yield return context.Pick("Gỡ mật khẩu", "Remove password");
    }

    public async Task<ActionOutcome> RunAsync(CreateShortLink command, CancellationToken cancellationToken)
    {
        context.Require("short_links", 2);
        var f = command.Changes;
        var secret = Password(f.PasswordMode);
        var created = await ToolCall.RunAsync(links.CreateShortLinkAsync(new ShortLinkCreation
        {
            Code = command.Code, TargetType = f.Type ?? "", TargetId = f.TargetId, TargetUrl = f.Url ?? "",
            Note = f.Note ?? "", UtmSource = f.Source ?? "", UtmMedium = f.Medium ?? "", UtmCampaign = f.Campaign ?? "",
            ExpiresAt = f.ExpiresAt ?? "", IsActive = f.Active ?? true, Password = secret ?? ""
        }, cancellationToken: cancellationToken));
        return Saved(created.Link, secret);
    }

    public async Task<ActionOutcome> RunAsync(EditShortLink command, CancellationToken cancellationToken)
    {
        context.Require("short_links", 4);
        var f = command.Changes;
        var secret = Password(f.PasswordMode);
        var update = new ShortLinkUpdate { Id = command.Id };
        if (f.Type != null) (update.TargetType, update.TargetId, update.TargetUrl) = (f.Type, f.TargetId, f.Url ?? "");
        if (f.Active.HasValue) update.IsActive = f.Active.Value;
        if (f.Note != null) update.Note = f.Note;
        if (f.Source != null) update.UtmSource = f.Source;
        if (f.Medium != null) update.UtmMedium = f.Medium;
        if (f.Campaign != null) update.UtmCampaign = f.Campaign;
        if (f.ExpiresAt != null) update.ExpiresAt = f.ExpiresAt;
        if (secret != null) update.Password = secret;
        var saved = await ToolCall.RunAsync(links.UpdateShortLinkAsync(update, cancellationToken: cancellationToken));
        return Saved(saved.Link, secret);
    }

    public async Task<ActionOutcome> RunAsync(DeleteShortLinks command, CancellationToken cancellationToken)
    {
        context.Require("short_links", 8);
        if (command.Ids.Length is < 1 or > 20 || command.Ids.Any(id => id <= 0)) throw new McpException("Invalid link IDs.");
        var result = await ToolCall.RunAsync(links.DeleteShortLinksAsync(new BatchDeletion { Ids = { command.Ids } },
            cancellationToken: cancellationToken));
        var n = result.DeletedCount;
        return new(context.Pick($"Đã xóa {n}/{command.Ids.Length} link.", $"Deleted {n}/{command.Ids.Length} links."),
            Partial: n != command.Ids.Length);
    }

    private static string? Password(string mode) => mode switch
    {
        "keep" => null, "remove" => "",
        "generate" => RandomNumberGenerator.GetString("abcdefghijkmnopqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789", 16),
        _ => throw new McpException("Invalid password mode.")
    };

    private ActionOutcome Saved(ShortLinkRecord link, string? secret) =>
        new(context.Pick($"Đã lưu link {link.ShortUrl}", $"Saved short link {link.ShortUrl}"),
            new(link.ShortUrl, "/s/" + link.Code, context.Pick("Mở link", "Open link")), secret);
}
