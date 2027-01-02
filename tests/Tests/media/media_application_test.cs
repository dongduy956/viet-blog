using Media.Application.Interfaces;
using Media.Application.Services;
using Media.Domain.Entities;
using Media.Domain.Interfaces;
using Media.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Mc = Contracts.Protos.Media;

namespace Tests;

[Collection("media_api")]
public class media_application_test(host_media host)
{
    [Fact]
    public async Task local_storage_uses_the_mime_extension_instead_of_the_client_extension()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorageService>();

        var uploaded = await storage.UploadAsync($"payload-{Guid.NewGuid():N}.exe", [1, 2, 3], "image/png");

        Assert.EndsWith(".png", uploaded.StorageKey, StringComparison.Ordinal);
        Assert.DoesNotContain(".exe", uploaded.StorageKey, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(Path.Combine(host.StoragePath, uploaded.StorageKey)));
        Assert.Equal($"/uploads/{uploaded.StorageKey}", uploaded.Url);
    }

    [Fact]
    public async Task list_can_start_with_the_largest_files()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IMediaApplicationService>();
        var uploaderId = UniqueId();
        var files = new[] { 10, 30, 20 }.Select(size =>
        {
            var file = CreateFile(uploaderId, $"{size}.png", "image/png", DateTime.UtcNow);
            file.FileSize = size;
            return file;
        }).ToArray();
        database.MediaFiles.AddRange(files);
        await database.SaveChangesAsync();

        var page = (await service.ListAsync(new Mc.FileParams { Limit = 2, UploaderId = uploaderId, SortBy = "size" })).ShouldSucceed();

        Assert.Equal([30L, 20L], page.Files.Select(file => file.FileSize));
        Assert.Equal((3L, ""), (page.TotalCount, page.After));
    }

    [Fact]
    public async Task list_returns_total_count_and_cursor_pages()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IMediaApplicationService>();
        var uploaderId = UniqueId();
        var baseTime = DateTime.UtcNow.AddMinutes(-10);
        var files = new[]
        {
            CreateFile(uploaderId, "one.png", "image/png", baseTime.AddMinutes(1)),
            CreateFile(uploaderId, "two.jpg", "image/jpeg", baseTime.AddMinutes(2)),
            CreateFile(uploaderId, "three.png", "image/png", baseTime.AddMinutes(3))
        };
        database.MediaFiles.AddRange(files);
        await database.SaveChangesAsync();

        var firstPage = (await service.ListAsync(new Mc.FileParams
        {
            Limit = 2,
            UploaderId = uploaderId
        })).ShouldSucceed();
        Assert.Equal(3, firstPage.TotalCount);
        Assert.Equal([files[2].Id, files[1].Id], firstPage.Files.Select(file => file.Id));
        Assert.NotEmpty(firstPage.After);

        var secondPage = (await service.ListAsync(new Mc.FileParams
        {
            After = firstPage.After,
            Limit = 2,
            UploaderId = uploaderId
        })).ShouldSucceed();
        Assert.Equal(3, secondPage.TotalCount);
        Assert.Equal([files[0].Id], secondPage.Files.Select(file => file.Id));
        Assert.NotEmpty(secondPage.Before);
        Assert.Empty(secondPage.After);

        var filtered = (await service.ListAsync(new Mc.FileParams
        {
            Limit = 10,
            Search = "one",
            MimeType = "image/png",
            UploaderId = uploaderId
        })).ShouldSucceed();
        var filteredFile = Assert.Single(filtered.Files);
        Assert.Equal(1, filtered.TotalCount);
        Assert.Equal(files[0].Id, filteredFile.Id);
    }

    [Fact]
    public async Task get_files_filters_invalid_ids_deduplicates_and_enforces_batch_limit()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IMediaApplicationService>();
        var uploaderId = UniqueId();
        var now = DateTime.UtcNow;
        var files = new[]
        {
            CreateFile(uploaderId, "one.png", "image/png", now),
            CreateFile(uploaderId, "two.jpg", "image/jpeg", now),
            CreateFile(uploaderId, "three.webp", "image/webp", now)
        };
        database.MediaFiles.AddRange(files);
        await database.SaveChangesAsync();

        var result = (await service.GetFilesAsync(GetFilesRequest(
            [files[1].Id, files[1].Id, 0, -1, long.MaxValue, files[0].Id]))).ShouldSucceed();

        Assert.Equal([files[0].Id, files[1].Id], result.Files.Select(file => file.Id).OrderBy(id => id));
        Assert.Empty((await service.GetFilesAsync(GetFilesRequest([]))).ShouldSucceed().Files);
        Assert.Empty((await service.GetFilesAsync(GetFilesRequest([0, -1]))).ShouldSucceed().Files);
        (await service.GetFilesAsync(GetFilesRequest(
            Enumerable.Range(1, 101).Select(id => (long)id))))
            .ShouldFail("At most 100 file IDs are allowed.");
    }

    [Theory]
    [InlineData(true, 400)]
    [InlineData(false, 503)]
    public async Task failed_upload_is_reported_and_not_saved(bool rejected, int statusCode)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IMediaUnitOfWork>();
        var service = new MediaApplicationService(uow, new FakeStorage { Error = new StorageException("cdn", rejected) });
        var uploaderId = UniqueId();

        var result = await service.UploadAsync(Upload(3), uploaderId);

        Assert.Equal(statusCode, Assert.Single(result.Errors).StatusCode);
        Assert.Empty(uow.MediaFiles.Query().Where(file => file.UploaderId == uploaderId));
    }

    [Fact]
    public async Task upload_keeps_where_the_file_is_and_its_dimensions()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IMediaUnitOfWork>();
        var service = new MediaApplicationService(uow, new FakeStorage());

        var uploaded = (await service.UploadAsync(Upload(3), UniqueId())).ShouldSucceed();

        var saved = (await uow.MediaFiles.GetByIdAsync(uploaded.Id))!;
        Assert.Equal(("cloudinary", "vietblog/abc", 1200, 800),
            (saved.StorageProvider, saved.StorageKey, saved.Width, saved.Height));
        Assert.Equal("https://cdn.test/abc.png", uploaded.Url);
    }

    [Fact]
    public async Task upload_over_ten_mebibytes_is_refused()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IMediaApplicationService>();

        (await service.UploadAsync(Upload(10 * 1024 * 1024 + 1), UniqueId()))
            .ShouldFail("File must be between 1 byte and 10 MB");
    }

    [Fact]
    public async Task failed_delete_keeps_the_record_so_it_can_be_tried_again()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IMediaUnitOfWork>();
        var storage = new FakeStorage();
        var service = new MediaApplicationService(uow, storage);
        var uploaded = (await service.UploadAsync(Upload(3), UniqueId())).ShouldSucceed();

        storage.Error = new StorageException("cdn", false);
        var failed = await service.DeleteAsync(new Mc.FileLookup { Id = uploaded.Id });
        Assert.Equal(503, Assert.Single(failed.Errors).StatusCode);
        Assert.NotNull(await uow.MediaFiles.GetByIdAsync(uploaded.Id));

        storage.Error = null;
        (await service.DeleteAsync(new Mc.FileLookup { Id = uploaded.Id })).ShouldSucceed();
        Assert.Equal(("cloudinary", "vietblog/abc"), storage.Deleted);
        Assert.Null(await uow.MediaFiles.GetByIdAsync(uploaded.Id));
    }

    private static Mc.FileUpload Upload(int size) => new()
    {
        FileContent = Google.Protobuf.ByteString.CopyFrom(new byte[size]),
        FileName = "a.png",
        MimeType = "image/png"
    };

    private sealed class FakeStorage : IFileStorageService
    {
        public StorageException? Error { get; set; }
        public (string, string) Deleted { get; private set; }

        public Task<StoredFile> UploadAsync(
            string fileName, byte[] content, string mimeType, CancellationToken cancellationToken = default) =>
            Error != null
                ? Task.FromException<StoredFile>(Error)
                : Task.FromResult(new StoredFile("cloudinary", "vietblog/abc", "https://cdn.test/abc.png", 1200, 800));

        public Task DeleteAsync(string provider, string storageKey, CancellationToken cancellationToken = default)
        {
            if (Error != null) return Task.FromException(Error);
            Deleted = (provider, storageKey);
            return Task.CompletedTask;
        }
    }

    private static Mc.FileBatch GetFilesRequest(IEnumerable<long> ids)
    {
        var request = new Mc.FileBatch();
        request.Ids.AddRange(ids);
        return request;
    }

    private static long UniqueId() => DateTime.UtcNow.Ticks;

    private static MediaFileEntity CreateFile(
        long uploaderId,
        string fileName,
        string mimeType,
        DateTime createdAt)
    {
        var uniqueName = $"{Guid.NewGuid():N}-{fileName}";
        return new MediaFileEntity
        {
            UploaderId = uploaderId,
            StorageKey = $"storage-{Guid.NewGuid():N}",
            FileName = uniqueName,
            OriginalFileName = uniqueName,
            Url = $"/uploads/{uniqueName}",
            MimeType = mimeType,
            FileSize = 1,
            CreatedAt = createdAt
        };
    }
}
