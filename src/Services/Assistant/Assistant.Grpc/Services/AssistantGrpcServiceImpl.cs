using Assistant.Application.Chat;
using Assistant.Application.Tools.Actions;
using Contracts.Protos.Assistant;
using Contracts.Results;
using Grpc.Core;

namespace Assistant.Grpc.Services;

public sealed class AssistantGrpcServiceImpl(AssistantChatService chat, ActionRunner actions) : AssistantGrpcService.AssistantGrpcServiceBase
{
    private const string BearerPrefix = "Bearer ";

    public override async Task Ask(
        AssistantQuestion request,
        IServerStreamWriter<AssistantAnswerPart> responseStream,
        ServerCallContext context)
    {
        var authorization = context.RequestHeaders.GetValue("authorization");
        var token = authorization?.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase) == true
            ? authorization[BearerPrefix.Length..].Trim()
            : null;
        var failure = await chat.AskAsync(
            request, token, part => responseStream.WriteAsync(part, context.CancellationToken), context.CancellationToken);
        if (failure != null)
            await responseStream.WriteAsync(
                ServiceResult<AssistantAnswerPart>.Failure(failure).ToGrpcResponse(part => part), context.CancellationToken);
    }

    public override async Task<AssistantActionResult> RunAction(AssistantActionRun request, ServerCallContext context)
    {
        // The actions read the language where the tools do.
        context.GetHttpContext().Request.Headers.AcceptLanguage = request.Locale == "en" ? "en" : "vi";
        var result = await actions.RunAsync(request.Operation, request.Arguments, context.CancellationToken);
        return result.ToGrpcResponse(outcome => new AssistantActionResult
        {
            Message = outcome.Message,
            Secret = outcome.Secret ?? string.Empty,
            Partial = outcome.Partial,
            References =
            {
                outcome.Reference is { } reference
                    ? [new AssistantReference { Title = reference.Title, Url = reference.Url, Detail = reference.Detail }]
                    : []
            }
        });
    }

    public override Task<AssistantStatus> GetStatus(AssistantStatusQuery request, ServerCallContext context) =>
        Task.FromResult(ServiceResult<AssistantStatus>.Success(new AssistantStatus { Available = chat.IsAvailable })
            .ToGrpcResponse(response => response));
}
