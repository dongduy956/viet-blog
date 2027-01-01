using System.Globalization;
using System.Text;
using ModelContextProtocol;

namespace Assistant.Application.Tools;

/// <summary>Finds the item a person means when they type only part of its name or leave out the accents.</summary>
public static class NameMatch
{
    private const double MinSharedWords = 0.6;
    private const double AllWords = 1;
    private const double WholePhrase = 4;
    private const double SameName = 5;
    private const int ShownCandidates = 10;

    public static T Require<T>(IEnumerable<T> items, string query, string kind, params Func<T, string>[] names) where T : class
    {
        var all = items.ToList();
        return Only(all, query, kind, MinSharedWords, names) ?? throw NotFound(kind, query, all.Select(names[0]));
    }

    /// <summary>Two people often share a family name, so every word must fit. Null when nobody does.</summary>
    public static T? Person<T>(IEnumerable<T> items, string query, string kind, params Func<T, string>[] names) where T : class =>
        Only(items, query, kind, AllWords, names);

    /// <summary>
    /// For changes, where a similar name is the wrong item: every word the person typed is a whole word of the name. "Văn An" does not
    /// stand for "Nguyễn Văn An" the other way around, and "An" is not "Anh".
    /// </summary>
    public static T? Certain<T>(IEnumerable<T> items, string query, string kind, params Func<T, string>[] names) where T : class =>
        Only(items, query, kind, AllWords, names, wholeWords: true);

    /// <summary>For a list that starts with the newest item, where several items may have the same name.</summary>
    public static T? Newest<T>(IEnumerable<T> items, string query, Func<T, string> name, bool certain = false) where T : class =>
        Closest(items, query, certain ? AllWords : MinSharedWords, [name], certain).FirstOrDefault();

    public static McpException NotFound(string kind, string query, IEnumerable<string> available, bool certain = false)
    {
        var closest = string.Join(", ", available.Where(name => name.Length > 0).Take(20).Select(name => PersonalData.Redact(name)));
        return new McpException($"No {kind} matches \"{PersonalData.Redact(query)}\"." +
            (closest.Length > 0 ? $" Available: {closest}." : " Ask the person for another name.") +
            (certain ? " Do not change another one instead. Tell the person it was not found, and let them choose." : string.Empty));
    }

    private static T? Only<T>(
        IEnumerable<T> items, string query, string kind, double minScore, Func<T, string>[] names, bool wholeWords = false) where T : class
    {
        var closest = Closest(items, query, minScore, names, wholeWords);
        if (closest.Count <= 1) return closest.FirstOrDefault();
        var candidates = closest.Take(ShownCandidates).Select(item =>
            PersonalData.Redact(names[0](item)) + (names.Length > 1 ? $" ({PersonalData.Redact(names[1](item))})" : string.Empty));
        throw new McpException($"{closest.Count} items match {kind} \"{PersonalData.Redact(query)}\": {string.Join(", ", candidates)}. " +
            "Call again with the full name of the one the person means, or ask which one.");
    }

    // Every item that fits equally well.
    private static List<T> Closest<T>(IEnumerable<T> items, string query, double minScore, Func<T, string>[] names, bool wholeWords = false)
    {
        var wanted = Normalize(query);
        if (wanted.Length == 0) return [];
        return items
            .Select(item => (Item: item, Score: names.Max(name => Score(Normalize(name(item)), wanted))))
            .Where(candidate => candidate.Score >= minScore && (!wholeWords || candidate.Score is AllWords or WholePhrase or SameName))
            .GroupBy(candidate => candidate.Score, candidate => candidate.Item)
            .MaxBy(group => group.Key)?.ToList() ?? [];
    }

    private static double Score(string name, string wanted)
    {
        if (name.Length == 0) return 0;
        if (name == wanted) return SameName;
        if ($" {name} ".Contains($" {wanted} ", StringComparison.Ordinal)) return WholePhrase;
        if ($" {name}".Contains($" {wanted}", StringComparison.Ordinal)) return 3;
        if ($" {wanted} ".Contains($" {name} ", StringComparison.Ordinal)) return 2;
        var words = wanted.Split(' ');
        return words.Count(word => $" {name} ".Contains($" {word} ", StringComparison.Ordinal)) / (double)words.Length;
    }

    /// <summary>"Công nghệ" -> "cong nghe". Keeps # and + so that C# and C++ stay different.</summary>
    public static string Normalize(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var character in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark) continue;
            var lower = char.ToLowerInvariant(character);
            if (lower == 'đ') result.Append('d');
            else if (char.IsLetterOrDigit(lower) || lower is '#' or '+') result.Append(lower);
            else if (result.Length > 0 && result[^1] != ' ') result.Append(' ');
        }
        return result.ToString().TrimEnd();
    }
}
