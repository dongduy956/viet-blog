using System.Net;
using System.Net.Sockets;

namespace Post.Application.ShortLinks;

public static class ShortLinkTargets
{
    public const int MaxLength = 2048;

    private static readonly string[] PrivateSuffixes = [".local", ".localhost", ".internal", ".lan", ".home.arpa"];

    private static readonly IPNetwork[] PrivateNetworks = new[]
    {
        "0.0.0.0/8", "10.0.0.0/8", "100.64.0.0/10", "127.0.0.0/8", "169.254.0.0/16", "172.16.0.0/12",
        "192.168.0.0/16", "224.0.0.0/3", "::/127", "fc00::/7", "fe80::/10", "ff00::/8"
    }.Select(IPNetwork.Parse).ToArray();

    /// <summary>Accepts a public http(s) address that does not lead back to a short link of this site.</summary>
    public static bool TryNormalize(string? raw, string? publicUrl, out string url)
    {
        url = string.Empty;
        var text = raw?.Trim() ?? string.Empty;
        if (text.Length is 0 or > MaxLength || text.Any(char.IsControl) ||
            !Uri.TryCreate(text, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https") || uri.UserInfo.Length > 0)
            return false;

        if (IsOwnSite(uri, publicUrl) ? LeadsToShortLink(uri) : IsPrivateHost(uri))
            return false;
        if (uri.AbsoluteUri.Length > MaxLength) return false;

        url = uri.AbsoluteUri;
        return true;
    }

    /// <summary>Adds the UTM labels to an address or a path, replacing labels of the same name.</summary>
    public static string WithCampaign(string url, string? source, string? medium, string? campaign)
    {
        var labels = new[] { ("utm_source", source), ("utm_medium", medium), ("utm_campaign", campaign) }
            .Where(label => !string.IsNullOrWhiteSpace(label.Item2)).ToArray();
        if (labels.Length == 0) return url;

        var hash = url.IndexOf('#');
        var fragment = hash < 0 ? string.Empty : url[hash..];
        var address = hash < 0 ? url : url[..hash];
        var mark = address.IndexOf('?');
        var query = mark < 0 ? string.Empty : address[(mark + 1)..];
        var parts = query.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(part => !labels.Any(label =>
                part.Split('=')[0].Equals(label.Item1, StringComparison.OrdinalIgnoreCase)))
            .Concat(labels.Select(label => $"{label.Item1}={Uri.EscapeDataString(label.Item2!.Trim())}"));
        return $"{(mark < 0 ? address : address[..mark])}?{string.Join('&', parts)}{fragment}";
    }

    private static bool IsOwnSite(Uri uri, string? publicUrl) =>
        Uri.TryCreate(publicUrl, UriKind.Absolute, out var site) &&
        uri.IdnHost.Equals(site.IdnHost, StringComparison.OrdinalIgnoreCase) &&
        // http://example.com and https://example.com are the same site.
        (uri.Port == site.Port || uri.IsDefaultPort && site.IsDefaultPort);

    private static bool LeadsToShortLink(Uri uri) =>
        Uri.UnescapeDataString(uri.AbsolutePath).Split('/', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault()?.Equals("s", StringComparison.OrdinalIgnoreCase) == true;

    private static bool IsPrivateHost(Uri uri)
    {
        var host = uri.IdnHost.TrimEnd('.');
        if (!IPAddress.TryParse(host, out var address))
            return !host.Contains('.') ||
                PrivateSuffixes.Any(suffix => host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));

        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        return address.AddressFamily is not (AddressFamily.InterNetwork or AddressFamily.InterNetworkV6) ||
            PrivateNetworks.Any(network => network.Contains(address));
    }
}
