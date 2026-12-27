using Auth.Application.Interfaces;
using Auth.Application.Services;
using Auth.Domain.Interfaces;
using Auth.Infrastructure.Sinks;
using Contracts.Protos.Auth;
using Google.Protobuf;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("api")]
public class avatar_flow_test(host_auth host)
{
    private const string Password = "Password123!";

    [Fact]
    public async Task register_with_avatar_saves_media_id()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var media = new FakeMediaClient { UploadResult = new MediaUploadResult(77, "http://media.test/avatar.png") };
        var service = CreateAuthService(scope, media);
        var suffix = Guid.NewGuid().ToString("N")[..8];

        var result = (await service.RegisterAsync(new Registration
        {
            Email = $"register_{suffix}@x.com",
            Username = $"register_{suffix}",
            DisplayName = "Avatar UserEntity",
            Password = Password,
            AvatarFileContent = ByteString.CopyFrom([1, 2, 3]),
            AvatarFileName = "avatar.png",
            AvatarMimeType = "image/png"
        })).ShouldSucceed();

        var saved = await scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>().Users.GetByIdAsync(result.UserId);
        Assert.True(result.AvatarUploaded);
        Assert.Equal(77, saved?.AvatarMediaId);
        Assert.Equal(1, media.UploadCalls);
    }

    [Fact]
    public async Task register_with_failed_avatar_still_creates_account()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var media = new FakeMediaClient { UploadException = new IOException("media unavailable") };
        var service = CreateAuthService(scope, media);
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var result = (await service.RegisterAsync(new Registration
        {
            Email = $"register_{suffix}@x.com",
            Username = $"register_{suffix}",
            DisplayName = "Avatar UserEntity",
            Password = Password,
            AvatarFileContent = ByteString.CopyFrom([1, 2, 3]),
            AvatarFileName = "avatar.png",
            AvatarMimeType = "image/png"
        })).ShouldSucceed();

        var saved = await scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>().Users.GetByIdAsync(result.UserId);
        Assert.False(result.AvatarUploaded);
        Assert.NotNull(saved);
        Assert.Null(saved.AvatarMediaId);
    }

    private static AuthService CreateAuthService(IServiceScope scope, IMediaGrpcClientService media)
        => new(
            scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>(),
            scope.ServiceProvider.GetRequiredService<IJwtService>(),
            scope.ServiceProvider.GetRequiredService<IMailEventPublisher>(),
            scope.ServiceProvider.GetRequiredService<IPasswordResetStore>(),
            scope.ServiceProvider.GetRequiredService<ILoginOtpStore>(),
            scope.ServiceProvider.GetRequiredService<IConfiguration>(),
            media);

    [Fact]
    public async Task update_avatar_persists_media_id_and_returns_media_url()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var media = new FakeMediaClient
        {
            UploadResult = new MediaUploadResult(77, "http://media.test/uploads/avatar-guid.jpg")
        };
        var service = CreateService(scope, media);
        var uow = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();
        var created = await CreateUserAsync(service);

        var updated = (await service.UpdateAsync(new UserUpdate
        {
            Id = created.Id,
            AvatarFileContent = ByteString.CopyFrom([1, 2, 3]),
            AvatarFileName = "avatar.jpg",
            AvatarMimeType = "image/jpeg",
            ActorId = 1
        })).ShouldSucceed();

        var saved = await uow.Users.GetByIdAsync(created.Id);
        Assert.NotNull(saved);
        Assert.Equal(77, saved.AvatarMediaId);
        Assert.Equal("http://media.test/uploads/avatar-guid.jpg", updated.AvatarUrl);
    }

    [Fact]
    public async Task update_avatar_upload_failure_is_not_silently_ignored()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var media = new FakeMediaClient
        {
            UploadException = new IOException("media upload failed")
        };
        var service = CreateService(scope, media);
        var created = await CreateUserAsync(service);

        var error = await Assert.ThrowsAsync<IOException>(() => service.UpdateAsync(new UserUpdate
        {
            Id = created.Id,
            AvatarFileContent = ByteString.CopyFrom([1, 2, 3]),
            AvatarFileName = "avatar.jpg",
            AvatarMimeType = "image/jpeg",
            ActorId = 1
        }));

        Assert.Equal("media upload failed", error.Message);
    }

    [Fact]
    public async Task update_with_empty_avatar_does_not_call_media_service()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var media = new FakeMediaClient();
        var service = CreateService(scope, media);
        var created = await CreateUserAsync(service);

        (await service.UpdateAsync(new UserUpdate
        {
            Id = created.Id,
            DisplayName = "Updated",
            ActorId = 1
        })).ShouldSucceed();

        Assert.Equal(0, media.UploadCalls);
    }

    [Fact]
    public async Task get_user_resolves_persisted_avatar_media_id_to_media_url()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var media = new FakeMediaClient
        {
            GetResult = new MediaUploadResult(88, "http://media.test/uploads/persisted-guid.png")
        };
        var service = CreateService(scope, media);
        var uow = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();
        var created = await CreateUserAsync(service);

        var entity = await uow.Users.GetByIdAsync(created.Id);
        Assert.NotNull(entity);
        entity.AvatarMediaId = 88;
        await uow.Users.UpdateAsync(entity);
        await uow.SaveChangesAsync();

        var loaded = (await service.GetByIdAsync(new UserLookup { Id = created.Id })).ShouldSucceed();

        Assert.NotNull(loaded);
        Assert.Equal("http://media.test/uploads/persisted-guid.png", loaded.AvatarUrl);
    }

    private static UserService CreateService(IServiceScope scope, FakeMediaClient media)
        => new(
            scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>(),
            media,
            scope.ServiceProvider.GetRequiredService<IUserSearchService>());

    private static async Task<CreatedUser> CreateUserAsync(UserService service)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        return (await service.CreateAsync(new UserCreation
        {
            Email = $"avatar_{suffix}@x.com",
            Username = $"avatar_{suffix}",
            DisplayName = "Avatar UserEntity",
            Password = Password,
            ActorId = 1
        })).ShouldSucceed();
    }

    private sealed class FakeMediaClient : IMediaGrpcClientService
    {
        public MediaUploadResult? UploadResult { get; init; }
        public MediaUploadResult? GetResult { get; init; }
        public Exception? UploadException { get; init; }
        public int UploadCalls { get; private set; }

        public Task<MediaUploadResult?> UploadAvatarAsync(
            byte[] fileContent, string fileName, string mimeType, long uploaderId,
            CancellationToken cancellationToken = default)
        {
            UploadCalls++;
            if (UploadException is not null) throw UploadException;
            return Task.FromResult(UploadResult);
        }

        public Task<MediaUploadResult?> GetFileAsync(
            long fileId, CancellationToken cancellationToken = default)
            => Task.FromResult(GetResult);

        public Task<List<MediaUploadResult>> GetFilesAsync(
            IReadOnlyCollection<long> fileIds, CancellationToken cancellationToken = default)
            => Task.FromResult(GetResult is null ? new List<MediaUploadResult>() : new List<MediaUploadResult> { GetResult });
    }
}
