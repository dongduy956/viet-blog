using System.Text.Json;
using System.Text.Json.Serialization;

namespace Assistant.Application.Tools;

/// <summary>A link the chat may show next to the answer. Built by the tool, never by the model.</summary>
public sealed record ToolReference(string Title, string Url, string Detail);

/// <summary>Every tool returns this shape: data, total and note for the model, references and action for the interface.</summary>
public sealed record ToolResult<T>(IReadOnlyList<T> Data, IReadOnlyList<ToolReference> References)
{
    /// <summary>How many items match, when the list only holds the first ones.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? Total { get; init; }

    /// <summary>What the model must know to read the figures correctly.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Note { get; init; }

    /// <summary>A change waiting for the person to confirm. Goes to the interface, not to the model.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PendingAction? Action { get; init; }
}

/// <summary>What the confirmation card shows, and the command that runs when the person presses Confirm.</summary>
public sealed record PendingAction(
    string Title, IReadOnlyList<string> Details, bool Dangerous, string Operation, JsonElement Arguments);
