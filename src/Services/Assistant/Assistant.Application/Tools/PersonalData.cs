using System.Text.RegularExpressions;

namespace Assistant.Application.Tools;

/// <summary>Everything a tool returns is sent to the AI provider, so contact details are removed first.</summary>
public static partial class PersonalData
{
    internal const string Hidden = "[hidden]";

    /// <summary>"duong@example.com" -> "d***@example.com", enough for a person to recognise their own address.</summary>
    public static string MaskEmail(string email)
    {
        var at = email.LastIndexOf('@');
        return at > 0 ? $"{email[0]}***{email[at..]}" : string.Empty;
    }

    /// <summary>For text written by people: comments, feedback, names, file names.</summary>
    public static string Redact(string? text) => Handle().Replace(RedactPost(text), Hidden);

    /// <summary>For published posts. Keeps words such as @media and @Component, which are code and not accounts.</summary>
    public static string RedactPost(string? text) =>
        string.IsNullOrEmpty(text) ? string.Empty : Phone().Replace(Telegram().Replace(Email().Replace(text, Hidden), Hidden), Hidden);

    public static string Redact(string? text, int maxLength) => Cut(Redact(text), maxLength);

    public static string RedactPost(string? text, int maxLength) => Cut(RedactPost(text), maxLength);

    // Cutting comes last: half an address would no longer be recognised.
    private static string Cut(string text, int maxLength)
    {
        var clean = text.Trim();
        return clean.Length > maxLength ? clean[..maxLength].TrimEnd() + "…" : clean;
    }

    [GeneratedRegex(@"[\p{L}\p{N}._%+\-]+@[\p{L}\p{N}\-]+(\.[\p{L}\p{N}\-]+)+")]
    private static partial Regex Email();

    [GeneratedRegex(@"(https?://)?(t\.me|telegram\.me)/\S+", RegexOptions.IgnoreCase)]
    private static partial Regex Telegram();

    [GeneratedRegex(@"(?<![\w@./])@[A-Za-z]\w{4,31}")]
    private static partial Regex Handle();

    // "+" and a country code, or a Vietnamese number: 0 (also 84) and 9 or 10 digits. Digits may be grouped in any way.
    [GeneratedRegex(@"(\(?\+\d([\s.\-()]*\d){8,14}|(?<!\d)\(?0[\s.\-()]*[1-9]([\s.\-()]*\d){8,9}|(?<!\d)84[35789]\d{8})(?!\d)")]
    private static partial Regex Phone();
}
