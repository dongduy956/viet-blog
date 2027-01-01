using System.Text.Json;

namespace Assistant.Application.Tools.Actions;

/// <summary>
/// The result of every tool that changes something. The tool only prepares a command; <see cref="ActionRunner"/> runs it after the
/// person confirmed the card, so neither the model nor text it reads can change anything by itself.
/// </summary>
internal static class Proposal
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        // The command comes back from the browser, so a missing or empty field must not reach a handler.
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    public const int Shown = 6;

    private const string Waiting =
        "NOT done yet. The person now sees a card with these lines and a Confirm button. Say in one sentence what will happen and ask " +
        "them to check the card and press Confirm. Do not say that it is done.";

    /// <param name="title">What happens, as the card heading. It comes back in the chat history, so without contact details.</param>
    /// <param name="details">What the person has to check before confirming.</param>
    /// <param name="dangerous">Cannot be undone, or reaches many people.</param>
    public static ToolResult<string> Of<TCommand>(
        string title, IEnumerable<string?> details, TCommand command, bool dangerous = false, string? note = null)
    {
        var lines = details.Where(line => !string.IsNullOrEmpty(line)).Select(line => line!).ToList();
        var heading = PersonalData.Redact(title);
        return new([heading, .. lines.Select(line => PersonalData.Redact(line))], [])
        {
            Note = ToolText.Notes(Waiting, note),
            Action = new PendingAction(
                heading, lines, dangerous, ActionRunner.NameOf(typeof(TCommand)), JsonSerializer.SerializeToElement(command, Json))
        };
    }

    public static string? Line(string label, string? value) => string.IsNullOrEmpty(value) ? null : $"{label}: {value}";

    public static string? Change(string label, string? before, string? after) =>
        after == null ? null : string.IsNullOrEmpty(before) ? $"{label}: {after}" : $"{label}: {before} → {after}";

    /// <summary>The first names, and how many are left.</summary>
    public static List<string> Some<T>(IReadOnlyCollection<T> items, Func<T, string> describe, Func<int, string> more) =>
        items.Count <= Shown ? items.Select(describe).ToList() : [.. items.Take(Shown).Select(describe), more(items.Count - Shown)];

    public static string Cut(string text, int maxLength)
    {
        var clean = text.Trim();
        return clean.Length > maxLength ? clean[..maxLength].TrimEnd() + "…" : clean;
    }
}
