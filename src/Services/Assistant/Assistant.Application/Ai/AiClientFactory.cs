using System.ClientModel;
using Microsoft.Extensions.AI;
using OpenAI;

namespace Assistant.Application.Ai;

public static class AiClientFactory
{
    public static IChatClient Create(AiOptions options) => options.Provider switch
    {
        AiOptions.Gemini => new Google.GenAI.Client(apiKey: options.ApiKey).AsIChatClient(options.Model),
        AiOptions.OpenAiCompatible => new OpenAIClient(
                // Local servers such as Ollama ignore the key, but the SDK requires one.
                new ApiKeyCredential(string.IsNullOrWhiteSpace(options.ApiKey) ? "none" : options.ApiKey),
                new OpenAIClientOptions { Endpoint = new Uri(options.BaseUrl) })
            .GetChatClient(options.Model)
            .AsIChatClient(),
        _ => throw new InvalidOperationException(
            $"Ai:Provider must be '{AiOptions.Gemini}' or '{AiOptions.OpenAiCompatible}'.")
    };
}
