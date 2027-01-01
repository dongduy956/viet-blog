using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Assistant.Application.Tools.Admin;
using Contracts.Protos.Post;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Actions;

public sealed record SetCommentStatus(long[] Ids, string Status);

public sealed record DeleteComments(long[] Ids);

[McpServerToolType]
public sealed class CommentActions(
    PostGrpcService.PostGrpcServiceClient posts,
    StaffLookup staffLookup,
    SiteLookup lookup,
    ToolContext context) : IActionHandler<SetCommentStatus>, IActionHandler<DeleteComments>
{
    private const int PageSize = 100;
    private const int MaxComments = 500;
    private const string SearchDescription = "Word in the comment, the writer's name or the post title";
    private const string LimitDescription = "How many of the newest matches to include. Leave out for all of them.";

    [McpServerTool(Name = "admin_comments_moderate", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("comments", 4)]
    [Description("Approves, rejects or marks comments as spam, one or many at once. Use when staff ask to do it: \"duyệt bình luận\", \"duyệt " +
        "hết bình luận đang chờ\", \"từ chối bình luận của Lan\", \"đánh dấu spam\". To only see them use admin_comments.")]
    public async Task<ToolResult<string>> ModerateAsync(
        [Description("approve, reject, spam, or pending = back to waiting for approval")]
        [AllowedValues("approve", "reject", "spam", "pending")]
        string action,
        [Description("Only comments that now have this status: pending = waiting for approval, approved, spam, rejected or any")]
        [AllowedValues("pending", "approved", "spam", "rejected", "any")]
        string status = "pending",
        [Description(SearchDescription)] string? search = null,
        [Description("Title, slug or link of one post")] string? post = null,
        [Description(ToolInput.FromDescription)] string? from = null,
        [Description(ToolInput.ToDescription)] string? to = null,
        [Description(LimitDescription)] int? limit = null,
        CancellationToken cancellationToken = default)
    {
        ToolInput.OneOf(action, "action", "approve", "reject", "spam", "pending");
        var target = action switch { "approve" => "approved", "reject" => "rejected", _ => action };
        if (target == status)
            throw new McpException($"status is what the comments are now, and they are already {status}. Say which ones to change: pending, " +
                "approved, spam or rejected, or any for all of them.");
        var (found, total) = await FindAsync(status, search, post, from, to, limit, cancellationToken);
        var comments = found.Where(comment => comment.Status != target).ToList();
        if (comments.Count == 0) throw NoneFound(status);
        var count = Count(comments.Count);
        return Proposal.Of(
            action switch
            {
                "approve" => context.Pick($"Duyệt {count}", $"Approve {count}"),
                "reject" => context.Pick($"Từ chối {count}", $"Reject {count}"),
                "spam" => context.Pick($"Đánh dấu {count} là spam", $"Mark {count} as spam"),
                _ => context.Pick($"Chuyển {count} về chờ duyệt", $"Move {count} back to pending")
            },
            await DescribeAsync(comments, status == "any", cancellationToken),
            new SetCommentStatus(comments.Select(comment => comment.Id).ToArray(), target),
            note: LeftOut(found.Count, total, limit));
    }

    [McpServerTool(Name = "admin_comments_delete", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("comments", 8)]
    [Description("Deletes comments for good, one or many at once. Use when staff ask for it: \"xóa bình luận\", \"xóa hết bình luận spam\". Needs " +
        "a status, a search word, a post or a date.")]
    public async Task<ToolResult<string>> DeleteAsync(
        [Description("Only comments with this status: pending, approved, spam, rejected or any")]
        [AllowedValues("any", "pending", "approved", "spam", "rejected")]
        string status = "any",
        [Description(SearchDescription)] string? search = null,
        [Description("Title, slug or link of one post")] string? post = null,
        [Description(ToolInput.FromDescription)] string? from = null,
        [Description(ToolInput.ToDescription)] string? to = null,
        [Description(LimitDescription)] int? limit = null,
        CancellationToken cancellationToken = default)
    {
        if (status == "any" && limit == null && new[] { search, post, from, to }.All(string.IsNullOrWhiteSpace))
            throw new McpException("This would delete every comment on the site. Ask the person which ones they mean.");
        var (comments, total) = await FindAsync(status, search, post, from, to, limit, cancellationToken);
        if (comments.Count == 0) throw NoneFound(status);
        var count = Count(comments.Count);
        return Proposal.Of(
            context.Pick($"Xóa {count}", $"Delete {count}"), await DescribeAsync(comments, status == "any", cancellationToken),
            new DeleteComments(comments.Select(comment => comment.Id).ToArray()), dangerous: true,
            note: LeftOut(comments.Count, total, limit));
    }

    public async Task<ActionOutcome> RunAsync(SetCommentStatus command, CancellationToken cancellationToken)
    {
        var result = await ToolCall.RunAsync(posts.UpdateCommentStatusesAsync(
            new CommentBatchStatusUpdate { Ids = { command.Ids }, Status = command.Status }, cancellationToken: cancellationToken));
        var count = Count(result.UpdatedCount);
        return new(command.Status switch
        {
            "approved" => context.Pick($"Đã duyệt {count}.", $"Approved {count}."),
            "rejected" => context.Pick($"Đã từ chối {count}.", $"Rejected {count}."),
            "spam" => context.Pick($"Đã đánh dấu {count} là spam.", $"Marked {count} as spam."),
            _ => context.Pick($"Đã chuyển {count} về chờ duyệt.", $"Moved {count} back to pending.")
        }, Page());
    }

    public async Task<ActionOutcome> RunAsync(DeleteComments command, CancellationToken cancellationToken)
    {
        var result = await ToolCall.RunAsync(posts.DeleteCommentsAsync(
            new BatchDeletion { Ids = { command.Ids } }, cancellationToken: cancellationToken));
        var count = Count(result.DeletedCount);
        return new(context.Pick($"Đã xóa {count}.", $"Deleted {count}."), Page());
    }

    private async Task<(List<CommentDto> Comments, long Total)> FindAsync(
        string status, string? search, string? post, string? from, string? to, int? limit, CancellationToken cancellationToken)
    {
        ToolInput.OneOf(status, "status", "any", "pending", "approved", "spam", "rejected");
        var wanted = Math.Clamp(limit ?? MaxComments, 1, MaxComments);
        var request = new AdminCommentParams
        {
            Status = status == "any" ? string.Empty : status,
            Search = search?.Trim() ?? string.Empty,
            CreatedAtFrom = ToolInput.From(from),
            CreatedAtTo = ToolInput.To(to),
            Limit = Math.Min(wanted, PageSize)
        };
        if (!string.IsNullOrWhiteSpace(post)) request.PostId = (await staffLookup.PostAsync(post, cancellationToken, certain: true)).Id;
        var found = new List<CommentDto>();
        long total;
        do
        {
            var page = await ToolCall.RunAsync(posts.ListAdminCommentsAsync(request, cancellationToken: cancellationToken));
            found.AddRange(page.Comments);
            total = page.TotalCount;
            if (page.Comments.Count == 0) break;
            request.After = page.After;
        } while (request.After.Length > 0 && found.Count < wanted);
        return (found.Take(wanted).ToList(), total);
    }

    private async Task<List<string>> DescribeAsync(List<CommentDto> comments, bool mixed, CancellationToken cancellationToken)
    {
        var authorOf = await lookup.CommentAuthorsAsync(comments.Take(Proposal.Shown), cancellationToken);
        var lines = Proposal.Some(comments, comment => $"{authorOf(comment)}: “{Proposal.Cut(comment.Content, 120)}” ({comment.PostTitle})",
            left => context.Pick($"và {Count(left)} khác", $"and {Count(left)} more"));
        // Spam among them must not go unnoticed behind "and 20 more".
        if (mixed)
            lines.Insert(0, context.Pick("Hiện đang: ", "Now: ") + string.Join(", ", comments.GroupBy(comment => comment.Status)
                .OrderByDescending(group => group.Count()).Select(group => $"{group.Count()} {StatusName(group.Key)}")));
        return lines;
    }

    private string StatusName(string status) => status switch
    {
        "pending" => context.Pick("chờ duyệt", "waiting"),
        "approved" => context.Pick("đã duyệt", "approved"),
        "rejected" => context.Pick("bị từ chối", "rejected"),
        _ => status
    };

    private static McpException NoneFound(string status) => new(status == "any"
        ? "No comment matches."
        : $"No comment with status {status} matches. Call again with status any if the person may mean another one.");

    private static string? LeftOut(int found, long total, int? limit) => limit == null && total > found
        ? $"Only the newest {found} of {total} are included. The rest needs another request afterwards."
        : null;

    private string Count(long count) =>
        ToolText.Count(count, "bình luận", count == 1 ? "comment" : "comments", context.Culture);

    private ToolReference Page() => new(context.Pick("Quản lý bình luận", "Comments"), "/admin/comments", string.Empty);
}
