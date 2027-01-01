using System.Reflection;

namespace Assistant.Application.Tools.Site;

public sealed record HelpArticle(string Topic, string TitleVi, string TitleEn, string Url, bool IsPublic, string Body);

/// <summary>Reads the articles in the Help folder, which are built into the assembly.</summary>
public static class HelpArticles
{
    private const string Prefix = "Help.";

    public static IReadOnlyDictionary<string, HelpArticle> All { get; } = Load();

    private static Dictionary<string, HelpArticle> Load()
    {
        var assembly = Assembly.GetExecutingAssembly();
        return assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(Prefix, StringComparison.Ordinal))
            .Select(name =>
            {
                using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
                return Parse(name[Prefix.Length..^".md".Length], reader.ReadToEnd().ReplaceLineEndings("\n"));
            })
            .ToDictionary(article => article.Topic);
    }

    private static HelpArticle Parse(string topic, string text)
    {
        var parts = text.Split("---\n", 3);
        var fields = parts[1].Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split(':', 2)).ToDictionary(field => field[0].Trim(), field => field[1].Trim());
        return new(topic, fields["title_vi"], fields["title_en"], fields["url"], fields["access"] == "public", parts[2].Trim());
    }
}
