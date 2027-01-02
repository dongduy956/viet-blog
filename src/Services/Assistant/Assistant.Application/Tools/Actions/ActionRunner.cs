using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Contracts.Results;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;

namespace Assistant.Application.Tools.Actions;

/// <summary>Runs one kind of command. Implemented by the class whose tool prepares it.</summary>
public interface IActionHandler<in TCommand>
{
    Task<ActionOutcome> RunAsync(TCommand command, CancellationToken cancellationToken);
}

/// <param name="Secret">Shown to the person once, such as a first password.</param>
/// <param name="Partial">Something was left unchanged because of an error.</param>
public sealed record ActionOutcome(string Message, ToolReference? Reference = null, string? Secret = null, bool Partial = false);

/// <summary>
/// Runs a command the person confirmed. It is reached through its own RPC and is not a tool, so the model cannot call it. Every
/// handler goes through the RPCs of the owning service with the person's token, and that service checks their role.
/// </summary>
public sealed class ActionRunner(IServiceProvider services, ToolContext context, ILogger<ActionRunner> logger)
{
    private const int MaxArgumentsLength = 200_000;

    private static readonly Dictionary<string, (Type Handler, Type Command)> Operations = typeof(ActionRunner).Assembly.GetTypes()
        .Where(type => type is { IsClass: true, IsAbstract: false })
        .SelectMany(type => type.GetInterfaces()
            .Where(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IActionHandler<>))
            .Select(contract => (Handler: type, Command: contract.GetGenericArguments()[0])))
        .ToDictionary(operation => NameOf(operation.Command));

    public static string NameOf(Type command) => command.Name;

    public async Task<ServiceResult<ActionOutcome>> RunAsync(string operation, string arguments, CancellationToken cancellationToken)
    {
        if (!Operations.TryGetValue(operation, out var found) || arguments.Length > MaxArgumentsLength) return Invalid();
        object? command;
        try
        {
            command = JsonSerializer.Deserialize(arguments, found.Command, Proposal.Json);
        }
        catch (JsonException)
        {
            return Invalid();
        }
        if (command == null) return Invalid();

        var started = Stopwatch.GetTimestamp();
        var status = 500;
        try
        {
            ActionOutcome outcome = await DispatchAsync(found.Handler, (dynamic)command, cancellationToken);
            status = 200;
            return ServiceResult<ActionOutcome>.Success(outcome);
        }
        catch (ServiceFailureException failure)
        {
            status = failure.StatusCode;
            return ServiceResult<ActionOutcome>.Failure(new ServiceError(
                failure.StatusCode, failure.Code is { Length: > 0 } code ? code : "action_failed", Explain(failure, context.Culture)));
        }
        catch (McpException exception)
        {
            status = 400;
            return ServiceResult<ActionOutcome>.Failure(ServiceError.Validation(exception.Message, code: "action_failed"));
        }
        finally
        {
            logger.LogInformation("Assistant action {Operation} by user {UserId} finished in {ElapsedMs} ms with status {Status}",
                operation, context.User.UserId, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds, status);
        }
    }

    private Task<ActionOutcome> DispatchAsync<TCommand>(Type handler, TCommand command, CancellationToken cancellationToken) =>
        ((IActionHandler<TCommand>)ActivatorUtilities.CreateInstance(services, handler)).RunAsync(command, cancellationToken);

    /// <summary>Runs one call per item and stops at the first error. An error on the first item means that nothing was changed.</summary>
    internal static async Task<(int Done, string? Problem)> EachAsync(long[] ids, CultureInfo culture, Func<long, Task> runAsync)
    {
        for (var index = 0; index < ids.Length; index++)
        {
            try
            {
                await runAsync(ids[index]);
            }
            catch (ServiceFailureException failure) when (index > 0)
            {
                return (index, Explain(failure, culture));
            }
        }
        return (ids.Length, null);
    }

    private static ServiceResult<ActionOutcome> Invalid() =>
        ServiceResult<ActionOutcome>.Failure(ServiceError.Validation("Unknown action.", "operation", "invalid_action"));

    // The services word their errors in English for developers.
    internal static string Explain(ServiceFailureException failure, CultureInfo culture) => failure switch
    {
        { Code: "short_link_code_taken" } => ToolText.Pick("Tên link này đã được dùng. Hãy chọn tên khác.", "This short code is taken. Choose another one.", culture),
        { Code: "short_link_url_invalid" } => ToolText.Pick("Địa chỉ đích không hợp lệ.", "Invalid destination address.", culture),
        { Code: "short_link_expiry_invalid" } => ToolText.Pick("Hãy chọn hạn dùng trong tương lai.", "Choose a future expiry date.", culture),
        { Code: "slug_taken" or "post_slug_taken" or "category_slug_taken" or "tag_slug_taken" or "series_slug_taken" } =>
            ToolText.Pick("Đường dẫn này đã được dùng rồi.", "This slug is already in use.", culture),
        { Code: "category_name_taken" or "role_name_taken" } => ToolText.Pick("Tên này đã được dùng rồi.", "This name is already in use.", culture),
        { Code: "role_code_taken" } => ToolText.Pick(
            "Mã vai trò này đã được dùng rồi, có thể bởi một vai trò đã xóa. Bạn cho mình một mã khác nhé.",
            "This role code is already in use, perhaps by a deleted role. Please give me another code.", culture),
        { Code: "email_taken" } => ToolText.Pick("Email này đã được dùng rồi.", "This e-mail address is already in use.", culture),
        { Code: "username_taken" } => ToolText.Pick("Tên đăng nhập này đã được dùng rồi.", "This username is already in use.", culture),
        { Code: "cannot_delete_current_user" } =>
            ToolText.Pick("Không thể xóa tài khoản đang đăng nhập.", "You cannot delete the account you are signed in with.", culture),
        { Code: "full_access_required" } => ToolText.Pick(
            "Chỉ người có toàn quyền mới thay đổi được tài khoản hoặc vai trò có toàn quyền.",
            "Only a person with full access can change accounts or roles that have full access.", culture),
        { Code: "system_role_read_only" } =>
            ToolText.Pick("Đây là vai trò hệ thống nên không sửa hay xóa được.", "This is a built-in role and cannot be changed or deleted.", culture),
        { Code: "permission_not_held" } => ToolText.Pick(
            "Bạn chỉ cấp được những quyền mà chính bạn đang có.", "You can only give permissions that you have yourself.", culture),
        { Code: "stronger_account" } => ToolText.Pick(
            "Chỉ người có mọi quyền của tài khoản này mới đổi được email của nó.",
            "Only a person who has every permission of this account can change its e-mail address.", culture),
        { Code: "publish_permission_required" } => ToolText.Pick(
            "Bạn cần quyền Xuất bản bài viết để đăng, gỡ hoặc lưu trữ bài.",
            "You need the publish permission on posts to publish, unpublish or archive a post.", culture),
        { Code: "broadcast_not_finished" } =>
            ToolText.Pick("Chỉ xóa được tin đã gửi xong hoặc gửi lỗi.", "Only completed or failed broadcasts can be deleted.", culture),
        { StatusCode: 401 } => ToolText.Pick("Bạn cần đăng nhập lại.", "You need to sign in again.", culture),
        { StatusCode: 403 } => ToolText.Pick("Tài khoản của bạn không có quyền làm việc này.", "Your account is not allowed to do this.", culture),
        { StatusCode: 404 } => ToolText.Pick("Mục này không còn nữa.", "This item no longer exists.", culture),
        { StatusCode: >= 500 } => ToolText.Pick(
            "Hệ thống chưa phản hồi nên chưa rõ đã xong hay chưa. Bạn kiểm tra lại trước khi thử lần nữa nhé.",
            "The service did not respond, so it is unclear whether this was done. Check before you try again.", culture),
        _ => failure.Message
    };
}
