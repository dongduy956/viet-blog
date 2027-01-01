using Assistant.Application.Chat;
using Contracts.Protos.Assistant;
using Contracts.Results;
using Grpc.Core;

namespace Assistant.Grpc.Services;

public sealed class AssistantGrpcServiceImpl(AssistantChatService chat) : AssistantGrpcService.AssistantGrpcServiceBase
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

    public override Task<AssistantStatus> GetStatus(AssistantStatusQuery request, ServerCallContext context) =>
        Task.FromResult(ServiceResult<AssistantStatus>.Success(new AssistantStatus { Available = chat.IsAvailable })
            .ToGrpcResponse(response => response));
}
