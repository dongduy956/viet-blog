using System.Globalization;
using System.Net.Mail;
using Contracts.Common;

namespace Auth.Application.Services;

/// <summary>
/// A setting the application itself uses. Its type, description and visibility come from here, not from the caller, and all of
/// them are public because the website reads them. The default applies while the database has no row for the key.
/// </summary>
internal sealed record SettingDefinition(
    string Key,
    string DefaultValue,
    string Description,
    Func<string, string?> Check,
    string ValueType = "string")
{
    private const int MaxUrlLength = 2_000;
    private const int MaxReadingGoal = 1_000;

    public static IReadOnlyDictionary<string, SettingDefinition> All { get; } = new SettingDefinition[]
    {
        new(SettingKeys.SiteName, "App", "Tên hiển thị của website", Required(Line(150))),
        new(SettingKeys.SiteTagline, "Những câu chuyện đẹp cho một cuộc sống ý nghĩa", "Thông điệp ngắn của website", Line(300)),
        new(SettingKeys.SiteDescription, "Nền tảng chia sẻ tri thức và công nghệ.", "Mô tả mặc định của website", Text(1_000)),
        new(SettingKeys.SiteLogo, "", "Ảnh logo của website", Url),
        new(SettingKeys.SiteFavicon, "", "Biểu tượng trên tab trình duyệt", Url),
        new(SettingKeys.ContactEmail, "support@app.local", "Email hỗ trợ chính", Required(Email)),
        new(SettingKeys.EditorialEmail, "", "Email biên tập", Email),
        new(SettingKeys.SecurityEmail, "", "Email bảo mật", Email),
        new(SettingKeys.Facebook, "", "Trang Facebook", Url),
        new(SettingKeys.Instagram, "", "Trang Instagram", Url),
        new(SettingKeys.YouTube, "", "Kênh YouTube", Url),
        new(SettingKeys.TikTok, "", "Kênh TikTok", Url),
        new(SettingKeys.LinkedIn, "", "Trang LinkedIn", Url),
        new(SettingKeys.RegistrationEnabled, "true", "Cho phép đăng ký tài khoản mới", Flag, "boolean"),
        new(SettingKeys.CommentsEnabled, "true", "Cho phép viết bình luận mới", Flag, "boolean"),
        new(SettingKeys.CommentApprovalRequired, "false", "Duyệt bình luận trước khi hiển thị", Flag, "boolean"),
        new(SettingKeys.MonthlyReadingGoal, "24", "Mục tiêu số bài đọc mỗi tháng của độc giả", ReadingGoal, "number"),
        new(SettingKeys.SeoTitle, "", "Tiêu đề SEO mặc định", Line(200)),
        new(SettingKeys.SeoDescription, "", "Mô tả SEO mặc định", Text(500)),
        new(SettingKeys.SeoShareImage, "", "Ảnh hiện khi chia sẻ liên kết", Url),
        new(SettingKeys.SeoIndexingEnabled, "true", "Cho phép công cụ tìm kiếm lập chỉ mục", Flag, "boolean")
    }.ToDictionary(definition => definition.Key, StringComparer.Ordinal);

    public static string Normalize(string value, string valueType) =>
        valueType == "boolean" ? value.Trim().ToLowerInvariant() : value.Trim();

    private static Func<string, string?> Required(Func<string, string?> check) =>
        value => value.Length == 0 ? "is required." : check(value);

    private static Func<string, string?> Text(int maxLength) =>
        value => value.Length > maxLength ? $"cannot exceed {maxLength:N0} characters." : null;

    private static Func<string, string?> Line(int maxLength) =>
        value => value.Any(char.IsControl) ? "must be a single line of text." : Text(maxLength)(value);

    private static string? Email(string value) =>
        value.Length == 0 || MailAddress.TryCreate(value, out var address) && address.Address == value
            ? null
            : "must be a valid email address.";

    private static string? Url(string value) =>
        value.Length == 0 || value.Length <= MaxUrlLength && Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? null
            : "must be a full http or https address.";

    private static string? Flag(string value) => value is "true" or "false" ? null : "must be true or false.";

    private static string? ReadingGoal(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var goal) && goal is >= 1 and <= MaxReadingGoal
            ? null
            : $"must be a whole number from 1 to {MaxReadingGoal:N0}.";
}
