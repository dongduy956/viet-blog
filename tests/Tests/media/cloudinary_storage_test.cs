using System.Net;
using System.Security.Cryptography;
using System.Text;
using Media.Domain.Interfaces;
using Media.Infrastructure.Configurations;
using Media.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Tests;

public class cloudinary_storage_test
{
    private const string UploadResponse = """
        {"public_id":"vietblog/abc","secure_url":"https://res.cloudinary.com/demo/image/upload/v1/vietblog/abc.jpg","width":1200,"height":800,"extra":true}
        """;

    [Fact]
    public async Task upload_sends_a_signed_request_and_returns_the_cdn_file()
    {
        var cdn = new FakeCdn(HttpStatusCode.OK, UploadResponse);

        var stored = await Router(cdn).UploadAsync("photo.exe", [1, 2, 3], "image/jpeg");

        Assert.Equal(
            new StoredFile("cloudinary", "vietblog/abc", "https://res.cloudinary.com/demo/image/upload/v1/vietblog/abc.jpg", 1200, 800),
            stored);
        Assert.Equal("https://api.cloudinary.com/v1_1/demo/image/upload", cdn.Url);
        Assert.StartsWith("vietblog/", cdn.Fields["public_id"]);
        Assert.Equal("key", cdn.Fields["api_key"]);
        Assert.Equal("jpg,png,webp,gif,pdf", cdn.Fields["allowed_formats"]);
        AssertSigned(cdn.Fields);
        Assert.DoesNotContain("secret", cdn.Fields.Values);
    }

    [Fact]
    public async Task pdf_has_no_image_dimensions()
    {
        var stored = await Router(new FakeCdn(HttpStatusCode.OK, UploadResponse))
            .UploadAsync("a.pdf", [1], "application/pdf");

        Assert.Null(stored.Width);
        Assert.Null(stored.Height);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, true)]
    [InlineData(HttpStatusCode.Unauthorized, false)]
    [InlineData(HttpStatusCode.TooManyRequests, false)]
    [InlineData(HttpStatusCode.InternalServerError, false)]
    public async Task upload_failure_tells_a_bad_file_from_a_cdn_problem(HttpStatusCode status, bool rejected)
    {
        var router = Router(new FakeCdn(status, """{"error":{"message":"Invalid image file"}}"""));

        var error = await Assert.ThrowsAsync<StorageException>(() => router.UploadAsync("a.png", [1], "image/png"));

        Assert.Equal(rejected, error.FileRejected);
    }

    [Theory]
    [InlineData("<html>bad gateway</html>")]
    [InlineData("{}")]
    public async Task unreadable_upload_response_is_a_cdn_problem(string body)
    {
        var error = await Assert.ThrowsAsync<StorageException>(() =>
            Router(new FakeCdn(HttpStatusCode.OK, body)).UploadAsync("a.png", [1], "image/png"));

        Assert.False(error.FileRejected);
    }

    [Theory]
    [InlineData("ok")]
    [InlineData("not found")]
    public async Task delete_clears_the_cdn_cache_and_accepts_a_missing_file(string result)
    {
        var cdn = new FakeCdn(HttpStatusCode.OK, $$"""{"result":"{{result}}"}""");

        await Router(cdn).DeleteAsync("cloudinary", "vietblog/abc");

        Assert.Equal("https://api.cloudinary.com/v1_1/demo/image/destroy", cdn.Url);
        Assert.Equal("vietblog/abc", cdn.Fields["public_id"]);
        Assert.Equal("true", cdn.Fields["invalidate"]);
        AssertSigned(cdn.Fields);
    }

    [Fact]
    public async Task delete_fails_when_the_cdn_does_not_confirm()
    {
        var router = Router(new FakeCdn(HttpStatusCode.OK, """{"result":"error"}"""));

        await Assert.ThrowsAsync<StorageException>(() => router.DeleteAsync("cloudinary", "vietblog/abc"));
    }

    [Fact]
    public async Task files_saved_on_disk_are_still_deleted_from_disk_after_moving_to_the_cdn()
    {
        var folder = Directory.CreateTempSubdirectory("app_media_").FullName;
        try
        {
            var path = Path.Combine(folder, "old.png");
            await File.WriteAllBytesAsync(path, [1]);
            var cdn = new FakeCdn(HttpStatusCode.OK, "{}");

            await Router(cdn, folder).DeleteAsync("local", "old.png");

            Assert.False(File.Exists(path));
            Assert.Null(cdn.Url);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("", "", "", false, true)]
    [InlineData("demo", "key", "secret", true, true)]
    [InlineData("demo", "", "secret", false, false)]
    public void partly_filled_keys_are_invalid(string cloud, string key, string secret, bool enabled, bool valid)
    {
        var options = new CloudinaryOptions { CloudName = cloud, ApiKey = key, ApiSecret = secret };

        Assert.Equal((enabled, valid), (options.IsEnabled, options.IsValid));
    }

    [Fact]
    public void default_disk_folder_is_outside_the_source_tree()
    {
        var path = new StorageOptions().ResolveLocalPath();

        Assert.True(Path.IsPathRooted(path));
        Assert.DoesNotContain(Directory.GetCurrentDirectory(), path, StringComparison.OrdinalIgnoreCase);
    }

    private static void AssertSigned(Dictionary<string, string> fields)
    {
        var signed = fields.Where(field => field.Key is not ("file" or "api_key" or "signature"))
            .OrderBy(field => field.Key, StringComparer.Ordinal)
            .Select(field => $"{field.Key}={field.Value}");
        var expected = Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('&', signed) + "secret")));
        Assert.Equal(expected, fields["signature"]);
    }

    private static FileStorageRouter Router(FakeCdn cdn, string? folder = null)
    {
        var options = Options.Create(new StorageOptions
        {
            LocalPath = folder ?? Path.GetTempPath(),
            Cloudinary = new CloudinaryOptions { CloudName = "demo", ApiKey = "key", ApiSecret = "secret" }
        });
        return new FileStorageRouter(options,
            new CloudinaryFileStorageService(new HttpClient(cdn), options,
                NullLogger<CloudinaryFileStorageService>.Instance));
    }

    private sealed class FakeCdn(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public string? Url { get; private set; }
        public Dictionary<string, string> Fields { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Url = request.RequestUri!.ToString();
            foreach (var part in (MultipartFormDataContent)request.Content!)
                Fields[part.Headers.ContentDisposition!.Name!.Trim('"')] = await part.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body) };
        }
    }
}
