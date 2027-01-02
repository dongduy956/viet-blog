using System.Security.Claims;
using Grpc.Core;

namespace Contracts.Common;

internal static class GrpcAuthorizationPolicy
{
    private static readonly IReadOnlyDictionary<string, Requirement> Requirements = BuildRequirements();

    public static void Enforce(string method, ClaimsPrincipal principal)
    {
        var normalizedMethod = method.TrimEnd('/');
        if (!Requirements.TryGetValue(normalizedMethod, out var requirement))
            return;

        if (principal.Identity?.IsAuthenticated != true)
        {
            throw new RpcException(
                new Status(StatusCode.Unauthenticated, "Authentication required"));
        }

        if (requirement.Module is null)
            return;

        var permissions = principal.FindAll("perm").Select(claim => claim.Value);
        var grantAllPermissions = principal.HasClaim(claim =>
            claim.Type == "grant_all_permissions" && claim.Value == "true");
        if (!PermissionChecker.HasAnyPermission(
                permissions,
                requirement.Module,
                requirement.ActionBit,
                grantAllPermissions))
        {
            throw new RpcException(
                new Status(StatusCode.PermissionDenied, "Insufficient permissions"));
        }
    }

    /// <summary>The module to write in the audit log for a method that changes something, or null.</summary>
    public static string? AuditedModule(string method)
    {
        var normalizedMethod = method.TrimEnd('/');
        if (AuditedMethods.TryGetValue(normalizedMethod, out var module)) return module;
        // Taking data out is worth knowing too.
        if (normalizedMethod.StartsWith(Jobs, StringComparison.OrdinalIgnoreCase) &&
            normalizedMethod.Contains("Export", StringComparison.OrdinalIgnoreCase)) return "exports";
        // Looking at the trash needs the right to delete, but changes nothing.
        var name = normalizedMethod[(normalizedMethod.LastIndexOf('/') + 1)..];
        var changes = !name.StartsWith("List", StringComparison.OrdinalIgnoreCase) &&
            !name.StartsWith("Get", StringComparison.OrdinalIgnoreCase);
        return changes && Requirements.TryGetValue(normalizedMethod, out var requirement) && requirement.ActionBit > 1
            ? requirement.Module
            : null;
    }

    private const string Jobs = "/jobs.JobGrpcService/";

    // Methods whose rights are not in the table below.
    private static readonly IReadOnlyDictionary<string, string> AuditedMethods = new Dictionary<string, string>(
        StringComparer.OrdinalIgnoreCase)
    {
        ["/auth.AuthGrpcService/ChangePassword"] = "account",
        ["/auth.AuthGrpcService/DeleteAccount"] = "account",
        ["/auth.AuthGrpcService/EnableTwoFactor"] = "account",
        ["/auth.AuthGrpcService/DisableTwoFactor"] = "account",
        [$"{Jobs}CreateBroadcast"] = "broadcasts",
        [$"{Jobs}CancelBroadcast"] = "broadcasts",
        [$"{Jobs}DeleteBroadcast"] = "broadcasts",
        [$"{Jobs}DeleteBroadcasts"] = "broadcasts"
    };

    private static IReadOnlyDictionary<string, Requirement> BuildRequirements()
    {
        var requirements = new Dictionary<string, Requirement>(StringComparer.OrdinalIgnoreCase);

        AddAuthenticated(requirements, "/auth.AuthGrpcService", "Logout", "ResendEmailConfirmation", "ChangePassword",
            "DeleteAccount", "GetTwoFactor", "BeginTwoFactor", "EnableTwoFactor", "DisableTwoFactor");
        AddPermissions(requirements, "/auth.AuthGrpcService", "audit_logs", ("ListAuditLogs", 1));
        AddPermissions(requirements, "/auth.AuthGrpcService", "settings",
            ("GetSettings", 1), ("UpdateSettings", 4));

        AddAuthenticated(requirements, "/auth.UserGrpcService",
            "GetCurrentUser", "UpdateCurrentUser", "FollowUser", "UnfollowUser",
            "GetFollowingUserIds", "ListFollowingUsers", "ListFollowers");
        AddPermissions(requirements, "/auth.UserGrpcService", "users",
            ("GetUser", 1), ("GetUsers", 1), ("CreateUser", 2), ("UpdateUser", 4),
            ("UpsertRoles", 4), ("DeleteUser", 8), ("DeleteUsers", 8));

        AddPermissions(requirements, "/auth.PermissionGrpcService", "roles",
            ("GetModulePermissions", 1), ("GetUserPermissions", 1),
            ("UpsertRolePermissions", 4));
        AddPermissions(requirements, "/auth.RoleGrpcService", "roles",
            ("GetRole", 1), ("GetRoles", 1), ("CreateRole", 2), ("UpdateRole", 4),
            ("DeleteRole", 8), ("DeleteRoles", 8));

        AddAuthenticated(requirements, "/post.PostGrpcService",
            "CreateComment", "SavePost", "UnsavePost", "GetSavedPostIds",
            "ListSavedPosts", "ListReadingHistory", "GetReaderDashboard",
            "RecordReadingProgress", "ListMyComments", "UpdateMyComment", "DeleteMyComment",
            "LikeComment", "UnlikeComment", "ReportComment", "ForgetMe");
        AddPermissions(requirements, "/post.PostGrpcService", "posts",
            ("GetPost", 1), ("ListPosts", 1), ("CreatePost", 2), ("UpdatePost", 4),
            ("DeletePost", 8), ("DeletePosts", 8), ("GetReadingReport", 1),
            ("ListDeletedPosts", 8), ("RestorePost", 8), ("ListPostRevisions", 1), ("GetPostRevision", 1));
        AddPermissions(requirements, "/post.PostGrpcService", "comments",
            ("ListAdminComments", 1), ("UpdateCommentStatus", 4), ("UpdateCommentStatuses", 4),
            ("DeleteComment", 8), ("DeleteComments", 8));
        AddPermissions(requirements, "/post.CategoryGrpcService", "categories",
            ("CreateCategory", 2), ("UpdateCategory", 4),
            ("DeleteCategory", 8), ("DeleteCategories", 8));
        AddPermissions(requirements, "/post.SeriesGrpcService", "series",
            ("CreateSeries", 2), ("UpdateSeries", 4),
            ("DeleteSeries", 8), ("DeleteSeriesBatch", 8));
        AddPermissions(requirements, "/post.TagGrpcService", "tags",
            ("CreateTag", 2), ("UpdateTag", 4), ("DeleteTag", 8), ("DeleteTags", 8));
        AddPermissions(requirements, "/post.ShortLinkGrpcService", "short_links",
            ("GetShortLink", 1), ("ListShortLinks", 1), ("GetShortLinkStats", 1),
            ("CreateShortLink", 2), ("UpdateShortLink", 4),
            ("DeleteShortLink", 8), ("DeleteShortLinks", 8));

        AddPermissions(requirements, "/media.MediaGrpcService", "media",
            ("GetFilesCatalog", 1), ("DeleteFile", 8));

        AddAuthenticated(requirements, "/notification.NotificationGrpcService",
            "GenerateConnectToken", "GetTelegramAccount", "DisconnectTelegram", "GetMyNewsletterSubscription",
            "UnsubscribeMyNewsletter", "ListMyNotifications", "MarkMyNotificationsRead", "ForgetMe");
        AddPermissions(requirements, "/notification.NotificationGrpcService", "notifications",
            ("GetBroadcastTracking", 1),
            ("GetTelegramSubscriptions", 1), ("DeactivateTelegramSubscription", 4),
            ("DeleteTelegramSubscription", 8), ("DeleteTelegramSubscriptions", 8), ("GetNewsletterSubscriptions", 1),
            ("DeactivateNewsletterSubscription", 4), ("DeleteNewsletterSubscription", 8),
            ("DeleteNewsletterSubscriptions", 8));

        // The owning service checks the exact permission for each action.
        AddAuthenticated(requirements, "/assistant.AssistantGrpcService", "RunAction");

        return requirements;
    }

    private static void AddAuthenticated(
        IDictionary<string, Requirement> requirements,
        string service,
        params string[] methods)
    {
        foreach (var method in methods)
            requirements[$"{service}/{method}"] = Requirement.Authenticated;
    }

    private static void AddPermissions(
        IDictionary<string, Requirement> requirements,
        string service,
        string module,
        params (string Method, long ActionBit)[] methods)
    {
        foreach (var (method, actionBit) in methods)
            requirements[$"{service}/{method}"] = new Requirement(module, actionBit);
    }

    private sealed record Requirement(string? Module, long ActionBit)
    {
        public static Requirement Authenticated { get; } = new(null, 0);
    }
}
