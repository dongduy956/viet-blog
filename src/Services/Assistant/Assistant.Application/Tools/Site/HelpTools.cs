using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Site;

public sealed record HelpText(string Title, string Page, string Text);

[McpServerToolType]
public sealed class HelpTools(ToolContext context)
{
    [McpServerTool(Name = "site_help", ReadOnly = true, UseStructuredContent = true)]
    [AllowAnonymous]
    [Description("The official guide to using the site. Use for every \"how do I\", \"where is\", \"why can't I\" and \"can I\" question " +
        "about accounts, reading, saving, comments, notifications, writing and site rules (\"làm sao\", \"cách\", \"ở đâu\", \"được không\"). " +
        "When the person asks you to do something for them, use the tool for that change instead, and this guide only if there is none.")]
    public ToolResult<HelpText> SiteHelp(
        [Description("""
            account_register = create an account; account_signin = sign in, sign out, forgotten or changed password, two-step sign-in, one-time code;
            profile = edit name, avatar, bio, e-mail, delete the account; reading_library = saved posts and reading history;
            reader_dashboard = personal reading statistics; search_and_browse = find, filter and sort posts, series, RSS;
            comments = write, reply, like, edit, delete, report, moderation; follow_authors = follow, and the bell for new posts; newsletter = e-mail subscription; telegram = Telegram notifications;
            language_and_theme = interface language, dark mode; write_for_site = become an author, publish posts;
            contact_and_report = support, report an error or abuse; terms; privacy; assistant = what you, the assistant, can do
            """)]
        [AllowedValues("account_register", "account_signin", "profile", "reading_library", "reader_dashboard", "search_and_browse",
            "comments", "follow_authors", "newsletter", "telegram", "language_and_theme", "write_for_site", "contact_and_report",
            "terms", "privacy", "assistant")]
        string topic) => Read(topic, isPublic: true);

    [McpServerTool(Name = "admin_help", ReadOnly = true, UseStructuredContent = true)]
    [RequireStaff]
    [Description("The official guide to the admin area. Use when a staff member asks how or where to do something in the admin pages " +
        "(create, edit, publish, approve, delete, import, export, send, configure), what a permission means, how the system works, " +
        "or what the system does not record. When they ask you to do it, use the tool for that change instead.")]
    public ToolResult<HelpText> AdminHelp(
        [Description("""
            admin_overview = menu, who sees what, audit log of who changed what; admin_dashboard; admin_posts = write, schedule, publish, archive, restore posts, older versions;
            admin_taxonomy = categories, tags, series; admin_comments = moderation; admin_media = files;
            admin_short_links = short links, QR codes, link passwords and where opens come from; admin_users = accounts;
            admin_roles_permissions = roles and permissions; admin_subscribers = newsletter and Telegram audience;
            admin_broadcasts = send and track messages; admin_import_export = Excel and CSV files; admin_settings = site settings;
            system_overview = services and how data flows; data_limits = what the system does not store or cannot do
            """)]
        [AllowedValues("admin_overview", "admin_dashboard", "admin_posts", "admin_taxonomy", "admin_comments", "admin_media",
            "admin_short_links", "admin_users", "admin_roles_permissions", "admin_subscribers", "admin_broadcasts", "admin_import_export", "admin_settings",
            "system_overview", "data_limits")]
        string topic) => Read(topic, isPublic: false);

    private ToolResult<HelpText> Read(string topic, bool isPublic)
    {
        if (!HelpArticles.All.TryGetValue(topic, out var article) || article.IsPublic != isPublic)
            throw new McpException("topic must be one of: " +
                string.Join(", ", HelpArticles.All.Values.Where(item => item.IsPublic == isPublic).Select(item => item.Topic).Order()) + ".");
        var title = ToolText.Pick(article.TitleVi, article.TitleEn, context.Culture);
        return new([new HelpText(title, article.Url, article.Body)],
            article.Url.Length > 0 ? [new ToolReference(title, article.Url, string.Empty)] : []);
    }
}
