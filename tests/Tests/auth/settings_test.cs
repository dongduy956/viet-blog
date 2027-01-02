using Auth.Application.Interfaces;
using Auth.Domain.Entities;
using Auth.Infrastructure.Persistence;
using Contracts.Common;
using Contracts.Protos.Auth;
using Grpc.Net.Client;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("api")]
public class settings_test(host_auth host)
{
    private static UpdateSettingItem Setting(
        string key,
        string value,
        string valueType,
        string? description,
        bool isPublic) => new()
        {
            Key = key,
            Value = value,
            ValueType = valueType,
            Description = description ?? string.Empty,
            IsPublic = isPublic
        };

    private static SettingUpdate UpdateRequest(params UpdateSettingItem[] settings)
    {
        var request = new SettingUpdate();
        request.Settings.AddRange(settings);
        return request;
    }

    [Fact]
    public async Task settings_can_be_upserted_and_listed()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISettingService>();
        var updaterId = await CreateUpdaterAsync(scope.ServiceProvider);
        var key = $"tests.setting_{Guid.NewGuid():N}";

        var updated = (await service.UpdateAsync(
            UpdateRequest(Setting(key, "42", "number", "Test value", false)),
            updaterId)).ShouldSucceed();

        var item = Assert.Single(updated.Settings);
        Assert.Equal(key, item.Key);
        Assert.Equal("42", item.Value);
        Assert.Equal("number", item.ValueType);
        var settings = (await service.ListAsync(new SettingParams())).ShouldSucceed();
        Assert.Contains(settings.Settings, setting => setting.Key == key && setting.Value == "42");
    }

    [Fact]
    public async Task public_settings_exclude_private_values()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISettingService>();
        var updaterId = await CreateUpdaterAsync(scope.ServiceProvider);
        var suffix = Guid.NewGuid().ToString("N")[..12];
        var publicKey = $"tests.public_{suffix}";
        var privateKey = $"tests.private_{suffix}";

        (await service.UpdateAsync(
            UpdateRequest(
                Setting(publicKey, "visible", "string", null, true),
                Setting(privateKey, "secret", "string", null, false)),
            updaterId)).ShouldSucceed();

        var settings = (await service.ListPublicAsync(new SettingParams())).ShouldSucceed();

        Assert.Contains(settings.Settings, setting => setting.Key == publicKey && setting.Value == "visible");
        Assert.DoesNotContain(settings.Settings, setting => setting.Key == privateKey);
    }

    [Fact]
    public async Task public_settings_rpc_does_not_expose_update_metadata()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISettingService>();
        var updaterId = await CreateUpdaterAsync(scope.ServiceProvider);
        var key = $"tests.public_rpc_{Guid.NewGuid():N}";
        (await service.UpdateAsync(
            UpdateRequest(Setting(key, "visible", "string", "Public test value", true)),
            updaterId)).ShouldSucceed();

        using var channel = GrpcChannel.ForAddress("http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var client = new Contracts.Protos.Auth.AuthGrpcService.AuthGrpcServiceClient(channel);
        var response = await client.ListPublicSettingsAsync(
            new Contracts.Protos.Auth.SettingParams());

        var setting = Assert.Single(response.Settings, item => item.Key == key);
        Assert.Equal(0, setting.UpdatedBy);
        Assert.Empty(setting.UpdatedAt);

        var json = Google.Protobuf.JsonFormatter.Default.Format(response);
        Assert.DoesNotContain("\"updatedBy\"", json);
        Assert.DoesNotContain("\"updatedAt\"", json);
    }

    [Fact]
    public async Task registration_setting_is_enforced_by_auth_service()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var settingService = scope.ServiceProvider.GetRequiredService<ISettingService>();
        var authService = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var updaterId = await CreateUpdaterAsync(scope.ServiceProvider);

        (await settingService.UpdateAsync(
            UpdateRequest(Setting(
                "content.registration_enabled",
                "false",
                "boolean",
                "Allow new registrations",
                false)),
            updaterId)).ShouldSucceed();

        try
        {
            var suffix = Guid.NewGuid().ToString("N")[..10];
            var result = await authService.RegisterAsync(new Registration
            {
                Email = $"disabled_{suffix}@example.com",
                Username = $"disabled_{suffix}",
                DisplayName = "Disabled registration",
                Password = "Password123!"
            });
            result.ShouldFail("Registration is currently disabled");
        }
        finally
        {
            (await settingService.UpdateAsync(
                UpdateRequest(Setting(
                    "content.registration_enabled",
                    "true",
                    "boolean",
                    "Allow new registrations",
                    false)),
                updaterId)).ShouldSucceed();
        }
    }

    [Theory]
    [InlineData("boolean", "not-a-boolean")]
    [InlineData("number", "not-a-number")]
    [InlineData("json", "{broken")]
    public async Task invalid_typed_setting_values_are_rejected(string valueType, string value)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISettingService>();

        var result = await service.UpdateAsync(
            UpdateRequest(Setting($"tests.invalid_{Guid.NewGuid():N}", value, valueType, null, false)),
            1);
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task settings_the_site_uses_are_listed_before_anyone_saves_them()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISettingService>();

        var all = (await service.ListAsync(new SettingParams())).ShouldSucceed();
        var published = (await service.ListPublicAsync(new SettingParams())).ShouldSucceed();

        foreach (var catalog in new[] { all, published })
        {
            var comments = Assert.Single(catalog.Settings, setting => setting.Key == SettingKeys.CommentsEnabled);
            Assert.Equal(("true", "boolean", true), (comments.Value, comments.ValueType, comments.IsPublic));
            Assert.Empty(comments.UpdatedAt);
        }
    }

    [Fact]
    public async Task known_settings_keep_their_type_and_visibility_and_show_who_changed_them()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISettingService>();
        var updaterId = await CreateUpdaterAsync(scope.ServiceProvider);

        (await service.UpdateAsync(
            UpdateRequest(
                new UpdateSettingItem { Key = SettingKeys.Facebook, Value = " https://facebook.com/vietblog " },
                Setting(SettingKeys.SeoIndexingEnabled, "False", "string", "Something else", false)),
            updaterId)).ShouldSucceed();

        var settings = (await service.ListAsync(new SettingParams())).ShouldSucceed().Settings;
        var facebook = settings.Single(setting => setting.Key == SettingKeys.Facebook);
        var indexing = settings.Single(setting => setting.Key == SettingKeys.SeoIndexingEnabled);
        Assert.Equal("https://facebook.com/vietblog", facebook.Value);
        Assert.Equal((updaterId, "Settings test updater"), (facebook.UpdatedBy, facebook.UpdatedByName));
        Assert.Equal(("false", "boolean", true), (indexing.Value, indexing.ValueType, indexing.IsPublic));
        Assert.NotEqual("Something else", indexing.Description);
    }

    [Theory]
    [InlineData(SettingKeys.SiteName, "  ")]
    [InlineData(SettingKeys.SiteName, "Two\nlines")]
    [InlineData(SettingKeys.ContactEmail, "")]
    [InlineData(SettingKeys.EditorialEmail, "not an email")]
    [InlineData(SettingKeys.SiteLogo, "javascript:alert(1)")]
    [InlineData(SettingKeys.TikTok, "tiktok.com/@vietblog")]
    [InlineData(SettingKeys.CommentsEnabled, "maybe")]
    [InlineData(SettingKeys.MonthlyReadingGoal, "0")]
    [InlineData(SettingKeys.MonthlyReadingGoal, "2.5")]
    public async Task invalid_values_of_known_settings_are_rejected_by_key(string key, string value)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISettingService>();

        var result = await service.UpdateAsync(UpdateRequest(new UpdateSettingItem { Key = key, Value = value }), 1);

        Assert.Equal((400, key), (Assert.Single(result.Errors).StatusCode, result.Errors[0].Target));
    }

    private static async Task<long> CreateUpdaterAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<AuthDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..12];
        var now = DateTime.UtcNow;
        var user = new UserEntity
        {
            Email = $"settings_{suffix}@example.com",
            Username = $"settings_{suffix}",
            DisplayName = "Settings test updater",
            PasswordHash = "test",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }
}
