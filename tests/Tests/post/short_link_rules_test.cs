using Post.Application.ShortLinks;

namespace Tests;

public class short_link_rules_test
{
    private const string Site = "https://vietblog.vn";

    [Theory]
    [InlineData("https://example.com", "https://example.com/")]
    [InlineData("  http://example.com/a?b=1#c  ", "http://example.com/a?b=1#c")]
    [InlineData("https://example.com/bài viết", "https://example.com/b%C3%A0i%20vi%E1%BA%BFt")]
    [InlineData("https://8.8.8.8/dns", "https://8.8.8.8/dns")]
    [InlineData("https://vietblog.vn/posts/a", "https://vietblog.vn/posts/a")]
    [InlineData("http://vietblog.vn/posts/a", "http://vietblog.vn/posts/a")]
    [InlineData("https://vietblog.vn:8443/s/abc", "https://vietblog.vn:8443/s/abc")]
    [InlineData("https://other.vn/s/abc", "https://other.vn/s/abc")]
    public void accepts_web_addresses(string raw, string expected)
    {
        Assert.True(ShortLinkTargets.TryNormalize(raw, Site, out var url));
        Assert.Equal(expected, url);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("example.com")]
    [InlineData("/posts/a")]
    [InlineData("//a.vn")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,x")]
    [InlineData("ftp://a.vn")]
    [InlineData("https://google.com@evil.vn")]
    [InlineData("https://a.vn/\r\nSet-Cookie: x=1")]
    [InlineData("http://localhost")]
    [InlineData("http://localhost.")]
    [InlineData("http://intranet")]
    [InlineData("http://a.local")]
    [InlineData("http://api.internal./x")]
    [InlineData("http://127.0.0.1")]
    [InlineData("http://2130706433")]
    [InlineData("http://0x7f.1")]
    [InlineData("http://10.1.2.3")]
    [InlineData("http://172.16.0.1")]
    [InlineData("http://192.168.1.1")]
    [InlineData("http://169.254.169.254")]
    [InlineData("http://100.64.0.1")]
    [InlineData("http://0.0.0.0")]
    [InlineData("http://[::1]")]
    [InlineData("http://[::ffff:10.0.0.1]")]
    [InlineData("http://[fd00::1]")]
    [InlineData("http://[fe80::1]")]
    [InlineData("https://vietblog.vn/s/abc")]
    [InlineData("http://vietblog.vn/s/abc")]
    [InlineData("https://VIETBLOG.vn/S/abc")]
    [InlineData("https://vietblog.vn//s/abc")]
    [InlineData("https://vietblog.vn/%73/abc")]
    public void refuses_dangerous_addresses(string? raw) =>
        Assert.False(ShortLinkTargets.TryNormalize(raw, Site, out _));

    [Fact]
    public void refuses_addresses_that_are_too_long()
    {
        const string start = "https://a.vn/";
        Assert.True(ShortLinkTargets.TryNormalize(start + new string('x', 2048 - start.Length), Site, out _));
        Assert.False(ShortLinkTargets.TryNormalize(start + new string('x', 2049 - start.Length), Site, out _));
    }

    [Fact]
    public void the_site_itself_is_allowed_even_on_a_development_address()
    {
        Assert.True(ShortLinkTargets.TryNormalize("http://localhost:3000/posts/a", "http://localhost:3000", out _));
        Assert.False(ShortLinkTargets.TryNormalize("http://localhost:3000/s/abc", "http://localhost:3000", out _));
        Assert.False(ShortLinkTargets.TryNormalize("http://localhost:3000/posts/a", null, out _));
    }

    [Theory]
    [InlineData("https://a.vn/p?utm_source=old&x=1#top", "facebook", null, null, "https://a.vn/p?x=1&utm_source=facebook#top")]
    [InlineData("/posts/a", null, null, "Tết 2027", "/posts/a?utm_campaign=T%E1%BA%BFt%202027")]
    [InlineData("https://a.vn/p?UTM_Source=old", "zalo", "social", "x&y", "https://a.vn/p?utm_source=zalo&utm_medium=social&utm_campaign=x%26y")]
    [InlineData("https://a.vn/p?utm_source=keep#c", null, "", null, "https://a.vn/p?utm_source=keep#c")]
    public void campaign_labels_replace_existing_ones(
        string url, string? source, string? medium, string? campaign, string expected) =>
        Assert.Equal(expected, ShortLinkTargets.WithCampaign(url, source, medium, campaign));

    [Fact]
    public void generated_codes_are_short_readable_and_random()
    {
        var codes = Enumerable.Range(0, 500).Select(_ => ShortLinkCodes.Create()).ToArray();

        Assert.Equal(codes.Length, codes.Distinct().Count());
        Assert.All(codes, code => Assert.Matches("^[2-9a-hjkmnp-z]{7}$", code));
        Assert.All(codes, code => Assert.True(ShortLinkCodes.IsValid(code)));
    }

    [Theory]
    [InlineData("tet-2027", true)]
    [InlineData("abc", true)]
    [InlineData("ab", false)]
    [InlineData("-abc", false)]
    [InlineData("abc-", false)]
    [InlineData("tết", false)]
    [InlineData("a b c", false)]
    [InlineData("Abc", false)]
    [InlineData("abc\n", false)]
    public void custom_codes_follow_the_rules(string code, bool valid) =>
        Assert.Equal(valid, ShortLinkCodes.IsValid(code));

    [Fact]
    public void custom_codes_can_hold_fifty_characters()
    {
        Assert.True(ShortLinkCodes.IsValid(new string('a', 50)));
        Assert.False(ShortLinkCodes.IsValid(new string('a', 51)));
        Assert.Equal("tet-2027", ShortLinkCodes.Normalize("  Tet-2027 "));
    }

    [Theory]
    [InlineData("https://l.facebook.com/l.php?u=x", null, "facebook")]
    [InlineData("https://m.me/x", null, "facebook")]
    [InlineData("https://chat.zalo.me/", null, "zalo")]
    [InlineData("https://t.me/x", null, "telegram")]
    [InlineData("android-app://org.telegram.messenger/", null, "telegram")]
    [InlineData("https://www.instagram.com/", null, "instagram")]
    [InlineData("https://www.tiktok.com/", null, "tiktok")]
    [InlineData("https://youtu.be/x", null, "youtube")]
    [InlineData("https://t.co/x", null, "x")]
    [InlineData("https://lnkd.in/x", null, "linkedin")]
    [InlineData("https://www.google.com.vn/", null, "google")]
    [InlineData("https://duckduckgo.com/", null, "search")]
    [InlineData("https://vietblog.vn/posts/a", null, "site")]
    [InlineData("https://notfacebook.com/", null, "other")]
    [InlineData("https://google.evil.vn/", null, "other")]
    [InlineData("not a url", null, "direct")]
    [InlineData(null, null, "direct")]
    [InlineData("", "Mozilla/5.0 (iPhone) Mobile [FBAN/FBIOS;FBAV/400]", "facebook")]
    [InlineData("", "Mozilla/5.0 (Linux; Android 14) Mobile Zalo android/24", "zalo")]
    [InlineData("", "Mozilla/5.0 (iPhone) Mobile Instagram 300", "instagram")]
    [InlineData("https://vietblog.vn/", "Mozilla/5.0 (iPhone) Mobile [FBAN/FBIOS]", "site")]
    public void source_comes_from_the_referring_site_or_app(string? referrer, string? userAgent, string source) =>
        Assert.Equal(source, ShortLinkVisitors.Source(referrer, userAgent, "vietblog.vn"));

    [Theory]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/140", "desktop")]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0) Mobile/15E148", "mobile")]
    [InlineData("Mozilla/5.0 (Linux; Android 14; Pixel 8) Chrome/140 Mobile Safari", "mobile")]
    [InlineData("Mozilla/5.0 (Linux; Android 14; SM-X900) Chrome/140 Safari", "tablet")]
    [InlineData("Mozilla/5.0 (iPad; CPU OS 18_0) Mobile/15E148", "tablet")]
    public void device_comes_from_the_browser(string userAgent, string device) =>
        Assert.Equal(device, ShortLinkVisitors.Device(userAgent));

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("facebookexternalhit/1.1", true)]
    [InlineData("Mozilla/5.0 (compatible; Googlebot/2.1)", true)]
    [InlineData("TelegramBot (like TwitterBot)", true)]
    [InlineData("WhatsApp/2.23", true)]
    [InlineData("curl/8.9", true)]
    [InlineData("Mozilla/5.0 HeadlessChrome/140", true)]
    [InlineData("Mozilla/5.0 (Linux; Android 14; CUBOT KINGKONG) Mobile", false)]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/140", false)]
    public void automated_visitors_are_recognised(string? userAgent, bool automated) =>
        Assert.Equal(automated, ShortLinkVisitors.IsAutomated(userAgent));
}
