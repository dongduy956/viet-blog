using System.Text.RegularExpressions;

namespace Post.Application.ShortLinks;

/// <summary>Reduces what a browser sends to a few fixed labels, so that nothing about the visitor is stored.</summary>
public static partial class ShortLinkVisitors
{
    private static readonly (string Source, string[] Hosts)[] Sites =
    [
        ("facebook", ["facebook.com", "fb.com", "fb.me", "m.me", "messenger.com"]),
        ("zalo", ["zalo.me", "zaloapp.com"]),
        ("telegram", ["t.me", "telegram.org", "telegram.me", "org.telegram.messenger"]),
        ("instagram", ["instagram.com"]),
        ("tiktok", ["tiktok.com"]),
        ("youtube", ["youtube.com", "youtu.be"]),
        ("x", ["x.com", "twitter.com", "t.co"]),
        ("linkedin", ["linkedin.com", "lnkd.in"]),
        ("google", ["com.google.android.googlequicksearchbox"]),
        ("search", ["bing.com", "duckduckgo.com", "yahoo.com", "coccoc.com", "baidu.com", "yandex.com", "yandex.ru"])
    ];

    private static readonly (string Source, string[] Marks)[] Apps =
    [
        ("instagram", ["Instagram"]),
        ("facebook", ["FBAN", "FBAV", "FB_IAB"]),
        ("zalo", ["Zalo"]),
        ("tiktok", ["TikTok", "musical_ly", "BytedanceWebview"]),
        ("linkedin", ["LinkedInApp"]),
        ("telegram", ["Telegram"])
    ];

    /// <param name="host">The host name on which the visitor opened the link.</param>
    public static string Source(string? referrer, string? userAgent, string? host)
    {
        if (!Uri.TryCreate(referrer, UriKind.Absolute, out var uri) || uri.Host.Length == 0)
            return Apps.FirstOrDefault(app => app.Marks.Any(mark =>
                userAgent?.Contains(mark, StringComparison.OrdinalIgnoreCase) == true)).Source ?? "direct";

        if (uri.Host.Equals(host?.Split(':')[0], StringComparison.OrdinalIgnoreCase)) return "site";
        if (GoogleRegex().IsMatch(uri.Host)) return "google";
        return Sites.FirstOrDefault(site => site.Hosts.Any(known =>
            uri.Host.Equals(known, StringComparison.OrdinalIgnoreCase) ||
            uri.Host.EndsWith("." + known, StringComparison.OrdinalIgnoreCase))).Source ?? "other";
    }

    /// <summary>The calendar day in Vietnam.</summary>
    public static DateOnly Day(DateTime utc) => DateOnly.FromDateTime(utc.AddHours(7));

    public static string Device(string? userAgent)
    {
        var agent = userAgent ?? string.Empty;
        var android = agent.Contains("Android", StringComparison.OrdinalIgnoreCase);
        var mobile = agent.Contains("Mobi", StringComparison.OrdinalIgnoreCase);
        if (agent.Contains("iPad", StringComparison.OrdinalIgnoreCase) ||
            agent.Contains("Tablet", StringComparison.OrdinalIgnoreCase) || android && !mobile)
            return "tablet";
        return mobile || android || agent.Contains("iPhone", StringComparison.OrdinalIgnoreCase) ? "mobile" : "desktop";
    }

    /// <summary>Crawlers, link previews and scripts. They follow the link but are not counted.</summary>
    public static bool IsAutomated(string? userAgent) =>
        string.IsNullOrWhiteSpace(userAgent) || AutomatedRegex().IsMatch(userAgent);

    [GeneratedRegex(@"(^|\.)google(\.com?)?\.[a-z]{2,3}$", RegexOptions.IgnoreCase)]
    private static partial Regex GoogleRegex();

    // Cubot is a phone brand, not a robot.
    [GeneratedRegex(@"(?<!cu)bot|crawl|spider|slurp|preview|facebookexternalhit|facebookcatalog|meta-external|embedly|" +
        @"whatsapp|vkshare|headless|lighthouse|pingdom|uptime|curl|wget|python|java/|go-http|axios|node|undici|okhttp|" +
        @"postman|libwww|httpclient|scrapy", RegexOptions.IgnoreCase)]
    private static partial Regex AutomatedRegex();
}
