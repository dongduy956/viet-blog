namespace Assistant.Application.Ai;

public sealed class AiOptions
{
    public const string SectionName = "Ai";
    public const string Gemini = "gemini";
    public const string OpenAiCompatible = "openai-compatible";

    public string Provider { get; set; } = Gemini;
    public string Model { get; set; } = "gemini-3.8-flash";
    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = string.Empty;

    public bool IsConfigured => Provider switch
    {
        Gemini => !string.IsNullOrWhiteSpace(ApiKey),
        OpenAiCompatible => !string.IsNullOrWhiteSpace(BaseUrl) && !string.IsNullOrWhiteSpace(Model),
        _ => false
    };
}
