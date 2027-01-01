using System.Text;

namespace Assistant.Application.Tools;

/// <summary>"Học C# cơ bản" -> "hoc-csharp-co-ban", like the slug the admin forms suggest.</summary>
internal static class Slug
{
    private const int MaxLength = 120;

    public static string From(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var character in NameMatch.Normalize(text).Replace("#", "sharp").Replace("+", "p"))
        {
            if (char.IsAsciiLetterOrDigit(character)) result.Append(character);
            else if (result.Length > 0 && result[^1] != '-') result.Append('-');
        }
        return result.ToString(0, Math.Min(result.Length, MaxLength)).Trim('-');
    }
}
