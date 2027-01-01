namespace Assistant.Application.Chat;

public sealed class AssistantOptions
{
    public const string SectionName = "Assistant";

    public bool Enabled { get; set; }
    public string McpEndpoint { get; set; } = "http://localhost:5009/mcp";
    public int DailyQuestionLimit { get; set; } = 200;
    public int TimeoutSeconds { get; set; } = 40;
}
