using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Post.Application.ShortLinks;

public static partial class ShortLinkCodes
{
    public const int MaxLength = 50;

    // No 0, o, 1, l or i, which are easy to confuse when a link is typed from print.
    private const string Alphabet = "23456789abcdefghjkmnpqrstuvwxyz";
    private const int GeneratedLength = 7;

    public static string Create() => RandomNumberGenerator.GetString(Alphabet, GeneratedLength);

    public static string Normalize(string code) => code.Trim().ToLowerInvariant();

    public static bool IsValid(string code) => CodeRegex().IsMatch(code);

    [GeneratedRegex(@"\A[a-z0-9][a-z0-9-]{1,48}[a-z0-9]\z")]
    private static partial Regex CodeRegex();
}
