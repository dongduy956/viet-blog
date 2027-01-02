using Contracts.Configurations;
using Contracts.Protos.Auth;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Contracts.Common;

/// <summary>The general settings that services other than Auth act on.</summary>
public sealed record SiteSettings(string Name, bool CommentsEnabled, bool CommentApprovalRequired)
{
    public static SiteSettings Default { get; } = new("App", CommentsEnabled: true, CommentApprovalRequired: false);
}

public interface ISiteSettingsReader
{
    ValueTask<SiteSettings> GetAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Reads the settings from Auth and keeps them for a short while. When Auth does not answer, the last known values stay in use.
/// </summary>
public sealed class SiteSettingsReader(IOptions<GrpcOptions> options, ILogger<SiteSettingsReader> logger)
    : ISiteSettingsReader, IDisposable
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    private readonly GrpcChannel? channel = string.IsNullOrWhiteSpace(options.Value.Auth)
        ? null
        : GrpcChannel.ForAddress(options.Value.Auth);
    private volatile Snapshot snapshot = new(SiteSettings.Default, 0);

    public async ValueTask<SiteSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        var current = snapshot;
        if (channel is null || Environment.TickCount64 < current.ExpiresAt) return current.Settings;

        var settings = current.Settings;
        try
        {
            var catalog = await new AuthGrpcService.AuthGrpcServiceClient(channel).ListPublicSettingsAsync(
                new SettingParams(), deadline: DateTime.UtcNow + Timeout, cancellationToken: cancellationToken);
            settings = Parse(catalog, settings);
        }
        catch (RpcException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Site settings could not be read from Auth. The last known values stay in use.");
        }

        snapshot = new Snapshot(settings, Environment.TickCount64 + (long)Lifetime.TotalMilliseconds);
        return settings;
    }

    public void Dispose() => channel?.Dispose();

    private static SiteSettings Parse(SettingCatalog catalog, SiteSettings fallback)
    {
        var values = catalog.Settings.ToDictionary(setting => setting.Key, setting => setting.Value);
        bool Flag(string key, bool otherwise) =>
            bool.TryParse(values.GetValueOrDefault(key), out var value) ? value : otherwise;
        var name = values.GetValueOrDefault(SettingKeys.SiteName)?.Trim();
        return new SiteSettings(
            string.IsNullOrEmpty(name) ? fallback.Name : name,
            Flag(SettingKeys.CommentsEnabled, fallback.CommentsEnabled),
            Flag(SettingKeys.CommentApprovalRequired, fallback.CommentApprovalRequired));
    }

    private sealed record Snapshot(SiteSettings Settings, long ExpiresAt);
}
