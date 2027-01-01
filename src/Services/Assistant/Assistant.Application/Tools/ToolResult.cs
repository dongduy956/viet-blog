namespace Assistant.Application.Tools;

/// <summary>A link the chat may show next to the answer. Built by the tool, never by the model.</summary>
public sealed record ToolReference(string Title, string Url, string Detail);

/// <summary>Every tool returns this shape: data for the model, references for the interface.</summary>
public sealed record ToolResult<T>(IReadOnlyList<T> Data, IReadOnlyList<ToolReference> References);
