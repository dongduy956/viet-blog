extern alias MediaGrpc;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Tests;

public class media_static_file_test
{
    [Fact]
    public async Task uploads_path_serves_files_from_configured_local_storage()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"app_media_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempPath);
        var fileName = "avatar-test.png";
        var expected = new byte[] { 1, 2, 3, 4 };
        await File.WriteAllBytesAsync(Path.Combine(tempPath, fileName), expected);

        try
        {
            await using var factory = new WebApplicationFactory<MediaGrpc::Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseSetting("Storage:LocalPath", tempPath);
                    builder.UseSetting("Storage:BaseUrl", "http://localhost/uploads");
                    builder.UseSetting("Jwt:PublicKey", TestSecurityConfiguration.JwtPublicKey);
                    builder.UseSetting(
                        "MediaUploadAuthorization:ServiceKey",
                        TestSecurityConfiguration.MediaUploadServiceKey);
                });
            using var client = factory.CreateClient();

            var response = await client.GetAsync($"/uploads/{fileName}");

            response.EnsureSuccessStatusCode();
            Assert.Equal(expected, await response.Content.ReadAsByteArrayAsync());
        }
        finally
        {
            Directory.Delete(tempPath, recursive: true);
        }
    }
}
