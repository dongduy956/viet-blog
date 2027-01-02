using System.Reflection;
using Contracts.Protos.Auth;
using Contracts.Protos.Jobs;
using Contracts.Protos.Notification;
using Contracts.Protos.Post;
using Google.Protobuf;

namespace Jobs.Application.Exports;

public static class ExportSources
{
    public const string Auth = "auth";
    public const string Jobs = "jobs";
    public const string Post = "post";
    public const string Notification = "notification";
}

[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class ExportDefinitionAttribute(
    string key,
    string resourceType,
    string source,
    string serviceName,
    string methodName) : Attribute
{
    public string Key { get; } = key;
    public string ResourceType { get; } = resourceType;
    public string Source { get; } = source;
    public string ServiceName { get; } = serviceName;
    public string MethodName { get; } = methodName;
}

[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
public sealed class ExportColumnAttribute(int order) : Attribute
{
    public int Order { get; } = order;
    public string? Header { get; init; }
    public string? Path { get; init; }
    public string Separator { get; init; } = ", ";
    public bool NullIfDefault { get; init; }
}

public abstract class ExportModel<TRequest, TResponse>
    where TRequest : class, IMessage<TRequest>, new()
    where TResponse : class, IMessage<TResponse>, new()
{
}

public sealed record ExportColumnDefinition(
    string Header,
    string Path,
    string Separator,
    bool NullIfDefault);

public sealed record ExportDefinition(
    string Key,
    string ResourceType,
    string Source,
    string ServiceName,
    string MethodName,
    Type RequestType,
    Type ResponseType,
    IReadOnlyList<ExportColumnDefinition> Columns);

public interface IExportDefinitionRegistry
{
    ExportDefinition Get(string key);
    IReadOnlyCollection<ExportDefinition> All { get; }
}

public sealed class ExportDefinitionRegistry : IExportDefinitionRegistry
{
    private readonly IReadOnlyDictionary<string, ExportDefinition> definitions;

    public ExportDefinitionRegistry()
    {
        definitions = typeof(ExportDefinitionRegistry).Assembly
            .GetTypes()
            .Where(type => !type.IsAbstract && FindModelBase(type) != null)
            .Select(CreateDefinition)
            .ToDictionary(definition => definition.Key, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyCollection<ExportDefinition> All => definitions.Values.ToArray();

    public ExportDefinition Get(string key) => definitions.TryGetValue(key, out var definition)
        ? definition
        : throw new InvalidOperationException($"Export definition '{key}' is not registered.");

    private static ExportDefinition CreateDefinition(Type modelType)
    {
        var attribute = modelType.GetCustomAttribute<ExportDefinitionAttribute>()
            ?? throw new InvalidOperationException($"Export model '{modelType.Name}' is missing its definition attribute.");
        var modelBase = FindModelBase(modelType)!;
        var genericArguments = modelBase.GetGenericArguments();
        var columns = modelType.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Select(property => (Property: property, Column: property.GetCustomAttribute<ExportColumnAttribute>()))
            .Where(item => item.Column != null)
            .OrderBy(item => item.Column!.Order)
            .Select(item => new ExportColumnDefinition(
                string.IsNullOrWhiteSpace(item.Column!.Header)
                    ? item.Property.Name
                    : item.Column.Header.Trim(),
                item.Column.Path ?? item.Property.Name,
                item.Column.Separator,
                item.Column.NullIfDefault))
            .ToArray();
        if (columns.Length == 0)
            throw new InvalidOperationException($"Export model '{modelType.Name}' has no columns.");

        return new ExportDefinition(
            attribute.Key,
            attribute.ResourceType,
            attribute.Source,
            attribute.ServiceName,
            attribute.MethodName,
            genericArguments[0],
            genericArguments[1],
            columns);
    }

    private static Type? FindModelBase(Type type)
    {
        for (var current = type; current != null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(ExportModel<,>))
                return current;
        }
        return null;
    }
}

[ExportDefinition("roles", "roles", ExportSources.Auth, "auth.RoleExportGrpcService", "StreamRoles")]
public sealed class RoleExportModel : ExportModel<RoleParams, RoleProfileMessage>
{
    [ExportColumn(1, Header = "ID")]
    public long Id { get; init; }
    [ExportColumn(2, Header = "Mã vai trò")]
    public string Code { get; init; } = "";
    [ExportColumn(3, Header = "Tên vai trò")]
    public string Name { get; init; } = "";
    [ExportColumn(4, Header = "Mô tả")]
    public string Description { get; init; } = "";
    [ExportColumn(5, Header = "Vai trò hệ thống")]
    public bool IsSystem { get; init; }
    [ExportColumn(6, Header = "Đang hoạt động")]
    public bool IsActive { get; init; }
    [ExportColumn(7, Header = "Ngày tạo")]
    public string CreatedAt { get; init; } = "";
}

[ExportDefinition("users", "users", ExportSources.Auth, "auth.UserExportGrpcService", "StreamUsers")]
public sealed class UserExportModel : ExportModel<UserParams, UserProfileMessage>
{
    [ExportColumn(1, Header = "ID")]
    public long Id { get; init; }
    [ExportColumn(2, Header = "Email")]
    public string Email { get; init; } = "";
    [ExportColumn(3, Header = "Tên đăng nhập")]
    public string Username { get; init; } = "";
    [ExportColumn(4, Header = "Tên hiển thị")]
    public string DisplayName { get; init; } = "";
    [ExportColumn(5, Header = "Giới thiệu")]
    public string Bio { get; init; } = "";
    [ExportColumn(6, Header = "Vai trò", Path = "Roles.Name")]
    public string Roles { get; init; } = "";
    [ExportColumn(7, Header = "Đang hoạt động")]
    public bool IsActive { get; init; }
    [ExportColumn(8, Header = "Ngày tạo")]
    public string CreatedAt { get; init; } = "";
}

[ExportDefinition("posts", "posts", ExportSources.Post, "post.PostExportGrpcService", "StreamPosts")]
public sealed class PostExportModel : ExportModel<PostParams, PostDto>
{
    [ExportColumn(1, Header = "ID")]
    public long Id { get; init; }
    [ExportColumn(2, Header = "Tác giả")]
    public string AuthorName { get; init; } = "";
    [ExportColumn(3, Header = "Danh mục", Path = "Category.Name")]
    public string Category { get; init; } = "";
    [ExportColumn(4, Header = "Tiêu đề")]
    public string Title { get; init; } = "";
    [ExportColumn(5, Header = "Đường dẫn")]
    public string Slug { get; init; } = "";
    [ExportColumn(6, Header = "Tóm tắt")]
    public string Summary { get; init; } = "";
    [ExportColumn(7, Header = "Loại nội dung")]
    public string ContentType { get; init; } = "";
    [ExportColumn(8, Header = "Nội dung")]
    public string Content { get; init; } = "";
    [ExportColumn(9, Header = "Trạng thái")]
    public string Status { get; init; } = "";
    [ExportColumn(10, Header = "Thời gian đọc (phút)")]
    public long ReadingTimeMinutes { get; init; }
    [ExportColumn(11, Header = "Lượt xem")]
    public long ViewCount { get; init; }
    [ExportColumn(12, Header = "Nổi bật")]
    public bool IsFeatured { get; init; }
    [ExportColumn(13, Header = "Thẻ", Path = "Tags.Name")]
    public string Tags { get; init; } = "";
    [ExportColumn(14, Header = "Loạt bài", Path = "Series.Title")]
    public string Series { get; init; } = "";
    [ExportColumn(15, Header = "Ngày xuất bản")]
    public string PublishedAt { get; init; } = "";
    [ExportColumn(16, Header = "Ngày tạo")]
    public string CreatedAt { get; init; } = "";
    [ExportColumn(17, Header = "Ngày cập nhật")]
    public string UpdatedAt { get; init; } = "";
}

[ExportDefinition("comments", "comments", ExportSources.Post, "post.CommentExportGrpcService", "StreamComments")]
public sealed class CommentExportModel : ExportModel<AdminCommentParams, CommentDto>
{
    [ExportColumn(1, Header = "ID")]
    public long Id { get; init; }
    [ExportColumn(2, Header = "Bài viết")]
    public string PostTitle { get; init; } = "";
    [ExportColumn(3, Header = "Đường dẫn bài viết")]
    public string PostSlug { get; init; } = "";
    [ExportColumn(4, Header = "Tên tác giả")]
    public string AuthorName { get; init; } = "";
    [ExportColumn(5, Header = "Email tác giả")]
    public string AuthorEmail { get; init; } = "";
    [ExportColumn(6, Header = "Bình luận cha", NullIfDefault = true)]
    public string ParentContent { get; init; } = "";
    [ExportColumn(7, Header = "Nội dung")]
    public string Content { get; init; } = "";
    [ExportColumn(8, Header = "Trạng thái")]
    public string Status { get; init; } = "";
    [ExportColumn(9, Header = "Ngày tạo")]
    public string CreatedAt { get; init; } = "";
    [ExportColumn(10, Header = "Ngày cập nhật")]
    public string UpdatedAt { get; init; } = "";
}

[ExportDefinition("categories", "categories", ExportSources.Post, "post.CategoryExportGrpcService", "StreamCategories")]
public sealed class CategoryExportModel : ExportModel<CategoryParams, CategoryProfileMessage>
{
    [ExportColumn(1, Header = "ID")]
    public long Id { get; init; }
    [ExportColumn(2, Header = "Tên danh mục")]
    public string Name { get; init; } = "";
    [ExportColumn(3, Header = "Đường dẫn")]
    public string Slug { get; init; } = "";
    [ExportColumn(4, Header = "Mô tả")]
    public string Description { get; init; } = "";
    [ExportColumn(5, Header = "Danh mục cha")]
    public string ParentName { get; init; } = "";
    [ExportColumn(6, Header = "Thứ tự")]
    public long SortOrder { get; init; }
    [ExportColumn(7, Header = "Đang hoạt động")]
    public bool IsActive { get; init; }
    [ExportColumn(8, Header = "Ngày tạo")]
    public string CreatedAt { get; init; } = "";
}

[ExportDefinition("series", "series", ExportSources.Post, "post.SeriesExportGrpcService", "StreamSeries")]
public sealed class SeriesExportModel : ExportModel<SeriesParams, SeriesProfileMessage>
{
    [ExportColumn(1, Header = "ID")]
    public long Id { get; init; }
    [ExportColumn(2, Header = "Tiêu đề")]
    public string Title { get; init; } = "";
    [ExportColumn(3, Header = "Đường dẫn")]
    public string Slug { get; init; } = "";
    [ExportColumn(4, Header = "Mô tả")]
    public string Description { get; init; } = "";
    [ExportColumn(5, Header = "Ảnh bìa")]
    public string CoverMediaName { get; init; } = "";
    [ExportColumn(6, Header = "Đang hoạt động")]
    public bool IsActive { get; init; }
    [ExportColumn(7, Header = "Ngày tạo")]
    public string CreatedAt { get; init; } = "";
}

[ExportDefinition("tags", "tags", ExportSources.Post, "post.TagExportGrpcService", "StreamTags")]
public sealed class TagExportModel : ExportModel<TagParams, TagProfileMessage>
{
    [ExportColumn(1, Header = "ID")]
    public long Id { get; init; }
    [ExportColumn(2, Header = "Tên thẻ")]
    public string Name { get; init; } = "";
    [ExportColumn(3, Header = "Đường dẫn")]
    public string Slug { get; init; } = "";
    [ExportColumn(4, Header = "Mô tả")]
    public string Description { get; init; } = "";
    [ExportColumn(5, Header = "Đang hoạt động")]
    public bool IsActive { get; init; }
    [ExportColumn(6, Header = "Ngày tạo")]
    public string CreatedAt { get; init; } = "";
}

[ExportDefinition("short_links", "short_links", ExportSources.Post, "post.ShortLinkExportGrpcService", "StreamShortLinks")]
public sealed class ShortLinkExportModel : ExportModel<ShortLinkParams, ShortLinkRecord>
{
    [ExportColumn(1, Header = "ID")]
    public long Id { get; init; }
    [ExportColumn(2, Header = "Link rút gọn")]
    public string ShortUrl { get; init; } = "";
    [ExportColumn(3, Header = "Loại đích")]
    public string TargetType { get; init; } = "";
    [ExportColumn(4, Header = "Tên đích")]
    public string TargetLabel { get; init; } = "";
    [ExportColumn(5, Header = "Địa chỉ đích")]
    public string TargetUrl { get; init; } = "";
    [ExportColumn(6, Header = "Ghi chú")]
    public string Note { get; init; } = "";
    [ExportColumn(7, Header = "Nguồn")]
    public string UtmSource { get; init; } = "";
    [ExportColumn(8, Header = "Kênh")]
    public string UtmMedium { get; init; } = "";
    [ExportColumn(9, Header = "Chiến dịch")]
    public string UtmCampaign { get; init; } = "";
    [ExportColumn(10, Header = "Có mật khẩu")]
    public bool HasPassword { get; init; }
    [ExportColumn(11, Header = "Từ nút chia sẻ")]
    public bool IsShared { get; init; }
    [ExportColumn(12, Header = "Trạng thái")]
    public string Status { get; init; } = "";
    [ExportColumn(13, Header = "Hết hạn")]
    public string ExpiresAt { get; init; } = "";
    [ExportColumn(14, Header = "Lượt mở")]
    public long ClickCount { get; init; }
    [ExportColumn(15, Header = "Mở gần nhất")]
    public string LastClickedAt { get; init; } = "";
    [ExportColumn(16, Header = "Người tạo")]
    public string CreatedByName { get; init; } = "";
    [ExportColumn(17, Header = "Ngày tạo")]
    public string CreatedAt { get; init; } = "";
}

[ExportDefinition(
    "newsletter-subscriptions",
    "newsletter-subscriptions",
    ExportSources.Notification,
    "notification.NotificationExportGrpcService",
    "StreamNewsletterSubscriptions")]
public sealed class NewsletterSubscriptionExportModel
    : ExportModel<SubscriberParams, SubscriberProfile>
{
    [ExportColumn(1, Header = "ID")]
    public long Id { get; init; }
    [ExportColumn(2, Header = "Email")]
    public string Email { get; init; } = "";
    [ExportColumn(3, Header = "Đang hoạt động")]
    public bool IsActive { get; init; }
    [ExportColumn(4, Header = "Ngày đăng ký")]
    public string SubscribedAt { get; init; } = "";
    [ExportColumn(5, Header = "Ngày hủy đăng ký")]
    public string UnsubscribedAt { get; init; } = "";
    [ExportColumn(6, Header = "Ngày tạo")]
    public string CreatedAt { get; init; } = "";
    [ExportColumn(7, Header = "Ngày cập nhật")]
    public string UpdatedAt { get; init; } = "";
}

[ExportDefinition(
    "telegram-subscriptions",
    "telegram-subscriptions",
    ExportSources.Notification,
    "notification.NotificationExportGrpcService",
    "StreamTelegramSubscriptions")]
public sealed class TelegramSubscriptionExportModel
    : ExportModel<SubscriberParams, TelegramSubscriberProfile>
{
    [ExportColumn(1, Header = "ID")]
    public long Id { get; init; }
    [ExportColumn(2, Header = "Người dùng")]
    public string UserName { get; init; } = "";
    [ExportColumn(3, Header = "Telegram ID")]
    public long TelegramUserId { get; init; }
    [ExportColumn(4, Header = "Tên người dùng Telegram")]
    public string TelegramUsername { get; init; } = "";
    [ExportColumn(5, Header = "Tên")]
    public string FirstName { get; init; } = "";
    [ExportColumn(6, Header = "Họ")]
    public string LastName { get; init; } = "";
    [ExportColumn(7, Header = "Ngôn ngữ")]
    public string LanguageCode { get; init; } = "";
    [ExportColumn(8, Header = "Đang hoạt động")]
    public bool IsActive { get; init; }
    [ExportColumn(9, Header = "Ngày đăng ký")]
    public string SubscribedAt { get; init; } = "";
    [ExportColumn(10, Header = "Ngày hủy đăng ký")]
    public string UnsubscribedAt { get; init; } = "";
    [ExportColumn(11, Header = "Ngày tạo")]
    public string CreatedAt { get; init; } = "";
    [ExportColumn(12, Header = "Ngày cập nhật")]
    public string UpdatedAt { get; init; } = "";
}

[ExportDefinition(
    "broadcasts",
    "broadcasts",
    ExportSources.Jobs,
    "jobs.BroadcastExportGrpcService",
    "StreamBroadcasts")]
public sealed class BroadcastExportModel : ExportModel<BroadcastListParams, BroadcastRecord>
{
    [ExportColumn(1, Header = "ID")]
    public string Id { get; init; } = "";
    [ExportColumn(2, Header = "Kênh")]
    public string Channel { get; init; } = "";
    [ExportColumn(3, Header = "Tiêu đề")]
    public string Subject { get; init; } = "";
    [ExportColumn(4, Header = "Số người nhận")]
    public int RecipientCount { get; init; }
    [ExportColumn(5, Header = "Người tạo")]
    public string RequestedByName { get; init; } = "";
    [ExportColumn(6, Header = "Trạng thái")]
    public string Status { get; init; } = "";
    [ExportColumn(7, Header = "Đã xử lý")]
    public long RowsWritten { get; init; }
    [ExportColumn(8, Header = "Thành công")]
    public int Succeeded { get; init; }
    [ExportColumn(9, Header = "Thất bại")]
    public int Failed { get; init; }
    [ExportColumn(10, Header = "Số lần thử")]
    public int Attempts { get; init; }
    [ExportColumn(11, Header = "Lỗi")]
    public string Error { get; init; } = "";
    [ExportColumn(12, Header = "Kết quả JSON")]
    public string ResultJson { get; init; } = "";
    [ExportColumn(13, Header = "Lịch gửi")]
    public string ScheduledAt { get; init; } = "";
    [ExportColumn(14, Header = "Ngày tạo")]
    public string CreatedAt { get; init; } = "";
    [ExportColumn(15, Header = "Bắt đầu")]
    public string StartedAt { get; init; } = "";
    [ExportColumn(16, Header = "Hoàn tất")]
    public string CompletedAt { get; init; } = "";
}
