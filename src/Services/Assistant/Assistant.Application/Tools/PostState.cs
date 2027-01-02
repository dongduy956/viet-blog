using System.Globalization;
using Contracts.Protos.Post;

namespace Assistant.Application.Tools;

/// <summary>A published post with a publication time in the future is not online yet.</summary>
internal static class PostState
{
    public const string Scheduled = "scheduled";

    public static string Of(PostDto post, TimeProvider time) =>
        post.Status == "published" && DateTimeOffset.TryParse(
            post.PublishedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var moment) && moment > time.GetUtcNow()
            ? Scheduled : post.Status;

    public static string Name(string status, CultureInfo culture) => status switch
    {
        "draft" => ToolText.Pick("Bản nháp", "Draft", culture),
        "published" => ToolText.Pick("Đã xuất bản", "Published", culture),
        Scheduled => ToolText.Pick("Đã lên lịch", "Scheduled", culture),
        "archived" => ToolText.Pick("Đã lưu trữ", "Archived", culture),
        _ => status
    };
}
