using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Contracts.Protos.Auth;
using Contracts.Protos.Notification;
using Contracts.Protos.Post;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Actions;

public sealed record SavePost(long PostId, string Title, string Slug, bool Saved);

public sealed record FollowAuthor(long UserId, string Name, string Url, bool Following);

public sealed record WriteComment(long PostId, string Title, string Slug, long ParentId, string Text);

public sealed record UpdateMyProfile(string? Name, string? Bio);

public sealed record SubscribeMe;

public sealed record DisconnectMyTelegram;

/// <summary>Changes the person asking makes for themselves. The owning services read who that is from the token.</summary>
[McpServerToolType]
public sealed class MyActions(
    UserGrpcService.UserGrpcServiceClient users,
    PostGrpcService.PostGrpcServiceClient posts,
    NotificationGrpcService.NotificationGrpcServiceClient notifications,
    SiteLookup lookup,
    ToolContext context)
    : IActionHandler<SavePost>, IActionHandler<FollowAuthor>, IActionHandler<WriteComment>, IActionHandler<UpdateMyProfile>,
        IActionHandler<SubscribeMe>, IActionHandler<DisconnectMyTelegram>
{
    private const int MaxCommentLength = 5000;

    [McpServerTool(Name = "my_library_update", ReadOnly = true, UseStructuredContent = true)]
    [Authorize]
    [Description("Saves a post for the person asking or takes it off their saved posts. Use for \"lưu bài này\", \"lưu bài ... giúp mình\", \"bỏ " +
        "lưu bài ...\".")]
    public async Task<ToolResult<string>> SaveAsync(
        [Description("Title, slug or link of the post")] string post,
        [Description("true = save, false = no longer saved")] bool saved = true,
        CancellationToken cancellationToken = default)
    {
        var found = await lookup.PostAsync(post, cancellationToken);
        return Proposal.Of(
            saved ? context.Pick($"Lưu bài: {found.Title}", $"Save post: {found.Title}")
                : context.Pick($"Bỏ lưu bài: {found.Title}", $"Remove from saved posts: {found.Title}"),
            [], new SavePost(found.Id, found.Title, found.Slug, saved));
    }

    [McpServerTool(Name = "my_follows_update", ReadOnly = true, UseStructuredContent = true)]
    [Authorize]
    [Description("Follows or unfollows an author for the person asking. Use for \"theo dõi tác giả ...\", \"bỏ theo dõi ...\".")]
    public async Task<ToolResult<string>> FollowAsync(
        [Description("Name or username of the author")] string author,
        [Description("true = follow, false = unfollow")] bool following = true,
        CancellationToken cancellationToken = default)
    {
        var found = await lookup.AuthorAsync(author, cancellationToken);
        if (found.Id == context.User.UserId) throw new McpException("People cannot follow themselves.");
        var name = SiteLookup.NameOf(found);
        return Proposal.Of(
            following ? context.Pick($"Theo dõi {name}", $"Follow {name}") : context.Pick($"Bỏ theo dõi {name}", $"Unfollow {name}"),
            [], new FollowAuthor(found.Id, name, SiteLookup.UrlOf(found), following));
    }

    [McpServerTool(Name = "my_comments_create", ReadOnly = true, UseStructuredContent = true)]
    [Authorize]
    [Description("Writes a comment on a post as the person asking, or a reply to a comment. Use for \"bình luận vào bài ... là ...\", \"trả lời " +
        "bình luận của Lan\". Use their own words; only write it yourself when they ask for that.")]
    public async Task<ToolResult<string>> CommentAsync(
        [Description("Title, slug or link of the post")] string post,
        [Description("Text of the comment")] string text,
        [Description("To reply: the writer's name or some words of that comment")] string? replyTo = null,
        CancellationToken cancellationToken = default)
    {
        var content = ToolInput.Required(text, "text", MaxCommentLength);
        var found = await lookup.PostAsync(post, cancellationToken);
        CommentDto? parent = null;
        var parentAuthor = string.Empty;
        if (!string.IsNullOrWhiteSpace(replyTo))
        {
            var comments = (await ToolCall.RunAsync(posts.ListCommentsAsync(
                new CommentParams { PostId = found.Id, Limit = 100, NewestFirst = true }, cancellationToken: cancellationToken))).Comments;
            var authorOf = await lookup.CommentAuthorsAsync(comments, cancellationToken);
            parent = NameMatch.Newest(comments, replyTo, authorOf) ?? NameMatch.Newest(comments, replyTo, comment => comment.Content)
                ?? throw new McpException("No such comment was found on this post. Ask the person which one they mean.");
            parentAuthor = authorOf(parent);
        }
        return Proposal.Of(
            parent == null ? context.Pick($"Bình luận vào bài: {found.Title}", $"Comment on: {found.Title}")
                : context.Pick($"Trả lời bình luận trong bài: {found.Title}", $"Reply to a comment on: {found.Title}"),
            [
                parent == null ? null : Proposal.Line(
                    context.Pick("Trả lời", "Reply to"), $"{parentAuthor}: “{PersonalData.Redact(parent.Content, 120)}”"),
                Proposal.Line(context.Pick("Nội dung", "Text"), content)
            ],
            new WriteComment(found.Id, found.Title, found.Slug, parent?.Id ?? 0, content));
    }

    [McpServerTool(Name = "my_profile_update", ReadOnly = true, UseStructuredContent = true)]
    [Authorize]
    [Description("Changes the display name or bio of the person asking. Use for \"đổi tên hiển thị của mình\", \"sửa giới thiệu của mình\". Username, " +
        "e-mail, password and picture cannot be changed here.")]
    public async Task<ToolResult<string>> ProfileAsync(
        [Description("New display name")] string? name = null,
        [Description("New bio")] string? bio = null,
        CancellationToken cancellationToken = default)
    {
        var newName = ToolInput.Optional(name, "name", 150);
        var newBio = ToolInput.Optional(bio, "bio", 2000);
        if (newName == null && newBio == null) throw new McpException("Give a new name or bio. Ask the person for it.");
        var current = await ToolCall.RunAsync(users.GetCurrentUserAsync(new CurrentUserParams(), cancellationToken: cancellationToken));
        return Proposal.Of(
            context.Pick("Sửa hồ sơ của bạn", "Update your profile"),
            [
                Proposal.Change(context.Pick("Tên hiển thị", "Display name"), current.DisplayName, newName),
                Proposal.Line(context.Pick("Giới thiệu mới", "New bio"), newBio)
            ],
            new UpdateMyProfile(newName, newBio));
    }

    [McpServerTool(Name = "my_subscriptions_update", ReadOnly = true, UseStructuredContent = true)]
    [Authorize]
    [Description("Subscribes the person asking to the e-mail newsletter (\"đăng ký nhận bản tin cho mình\") or disconnects their Telegram (\"ngắt " +
        "kết nối Telegram\", \"tắt thông báo Telegram\"). Connecting Telegram and leaving the newsletter are not possible here: see site_help.")]
    public async Task<ToolResult<string>> SubscriptionAsync(
        [Description("newsletter_subscribe or telegram_disconnect")]
        [AllowedValues("newsletter_subscribe", "telegram_disconnect")]
        string action,
        CancellationToken cancellationToken = default)
    {
        ToolInput.OneOf(action, "action", "newsletter_subscribe", "telegram_disconnect");
        if (action == "telegram_disconnect")
            return Proposal.Of(
                context.Pick("Ngắt kết nối Telegram của bạn", "Disconnect your Telegram"),
                [context.Pick("Bạn sẽ không nhận thông báo qua Telegram nữa.", "You will no longer get messages on Telegram.")],
                new DisconnectMyTelegram());
        var user = await ToolCall.RunAsync(users.GetCurrentUserAsync(new CurrentUserParams(), cancellationToken: cancellationToken));
        return Proposal.Of(
            context.Pick("Đăng ký nhận bản tin qua email", "Subscribe to the newsletter"), [Proposal.Line("Email", user.Email)], new SubscribeMe());
    }

    public async Task<ActionOutcome> RunAsync(SavePost command, CancellationToken cancellationToken)
    {
        var target = new PostTarget { Id = command.PostId };
        await ToolCall.RunAsync(command.Saved
            ? posts.SavePostAsync(target, cancellationToken: cancellationToken)
            : posts.UnsavePostAsync(target, cancellationToken: cancellationToken));
        return new(command.Saved ? context.Pick("Đã lưu bài.", "The post is saved.") : context.Pick("Đã bỏ lưu bài.", "The post is no longer saved."),
            new ToolReference(command.Title, SiteLookup.PostUrl(command.Slug), string.Empty));
    }

    public async Task<ActionOutcome> RunAsync(FollowAuthor command, CancellationToken cancellationToken)
    {
        var target = new UserFollowTarget { UserId = command.UserId };
        await ToolCall.RunAsync(command.Following
            ? users.FollowUserAsync(target, cancellationToken: cancellationToken)
            : users.UnfollowUserAsync(target, cancellationToken: cancellationToken));
        return new(
            command.Following ? context.Pick($"Đã theo dõi {command.Name}.", $"You now follow {command.Name}.")
                : context.Pick($"Đã bỏ theo dõi {command.Name}.", $"You no longer follow {command.Name}."),
            new ToolReference(command.Name, command.Url, string.Empty));
    }

    public async Task<ActionOutcome> RunAsync(WriteComment command, CancellationToken cancellationToken)
    {
        await ToolCall.RunAsync(posts.CreateCommentAsync(new CommentCreation
        {
            PostId = command.PostId, UserId = context.User.UserId, ParentId = command.ParentId, Content = command.Text
        }, cancellationToken: cancellationToken));
        return new(context.Pick("Đã gửi bình luận.", "Your comment is posted."),
            new ToolReference(command.Title, SiteLookup.PostUrl(command.Slug), string.Empty));
    }

    public async Task<ActionOutcome> RunAsync(UpdateMyProfile command, CancellationToken cancellationToken)
    {
        var request = new CurrentUserUpdate();
        if (command.Name != null) request.DisplayName = command.Name;
        if (command.Bio != null) request.Bio = command.Bio;
        await ToolCall.RunAsync(users.UpdateCurrentUserAsync(request, cancellationToken: cancellationToken));
        return new(context.Pick("Đã cập nhật hồ sơ của bạn.", "Your profile is updated."), Profile());
    }

    public async Task<ActionOutcome> RunAsync(SubscribeMe command, CancellationToken cancellationToken)
    {
        var user = await ToolCall.RunAsync(users.GetCurrentUserAsync(new CurrentUserParams(), cancellationToken: cancellationToken));
        var result = await ToolCall.RunAsync(notifications.SubscribeNewsletterAsync(
            new NewsletterSubscription { Email = user.Email }, cancellationToken: cancellationToken));
        return new(result.AlreadySubscribed
            ? context.Pick("Bạn đã đăng ký nhận bản tin từ trước rồi.", "You were already subscribed.")
            : context.Pick("Đã đăng ký nhận bản tin.", "You are now subscribed."));
    }

    public async Task<ActionOutcome> RunAsync(DisconnectMyTelegram command, CancellationToken cancellationToken)
    {
        await ToolCall.RunAsync(notifications.DisconnectTelegramAsync(
            new TelegramAccountTarget { UserId = context.User.UserId }, cancellationToken: cancellationToken));
        return new(context.Pick("Đã ngắt kết nối Telegram.", "Telegram is disconnected."), Profile());
    }

    private ToolReference Profile() => new(context.Pick("Trang cá nhân", "My profile"), "/ca-nhan", string.Empty);
}
