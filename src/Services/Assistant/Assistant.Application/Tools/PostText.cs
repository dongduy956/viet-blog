using System.Net;
using System.Text.RegularExpressions;

namespace Assistant.Application.Tools;

/// <summary>Turns Markdown or HTML content into plain text.</summary>
internal static partial class PostText
{
    public static string Plain(string content)
    {
        var text = Blocks().Replace(content, " ");
        text = Tags().Replace(text, " ");
        text = Images().Replace(text, " ");
        text = Links().Replace(text, "$1");
        return Spaces().Replace(WebUtility.HtmlDecode(text), " ").Trim();
    }

    [GeneratedRegex(@"<(script|style)\b.*?</\1>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Blocks();

    [GeneratedRegex(@"</?[a-zA-Z][^>]*>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"!\[[^\]]*\]\([^)]*\)")]
    private static partial Regex Images();

    [GeneratedRegex(@"\[([^\]]*)\]\([^)]*\)")]
    private static partial Regex Links();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
