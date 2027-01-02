using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Media.Domain.Interfaces;
using Media.Infrastructure.Configurations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Media.Infrastructure.Services;

public class CloudinaryFileStorageService(
    HttpClient http,
    IOptions<StorageOptions> options,
    ILogger<CloudinaryFileStorageService> logger)
{
    public const string Provider = "cloudinary";
    private const string Folder = "vietblog";
    private readonly CloudinaryOptions cloudinary = options.Value.Cloudinary;

    public async Task<StoredFile> UploadAsync(byte[] content, string mimeType, CancellationToken cancellationToken)
    {
        var response = await SendAsync("upload", new()
        {
            // The MIME type comes from the browser, so the CDN checks the real content.
            ["allowed_formats"] = "jpg,png,webp,gif,pdf",
            ["public_id"] = $"{Folder}/{Guid.NewGuid():N}"
        }, content, cancellationToken);
        if (string.IsNullOrEmpty(response.PublicId) || string.IsNullOrEmpty(response.SecureUrl))
            throw new StorageException("Cloudinary returned no file address", fileRejected: false);

        // Cloudinary also reports a page size for PDF files.
        var isImage = mimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);
        return new StoredFile(Provider, response.PublicId, response.SecureUrl,
            isImage ? response.Width : null, isImage ? response.Height : null);
    }

    public async Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        var response = await SendAsync("destroy", new()
        {
            ["invalidate"] = "true",
            ["public_id"] = storageKey
        }, null, cancellationToken);
        if (response.Result is not ("ok" or "not found"))
            throw new StorageException($"Cloudinary did not delete the file: {response.Result}", fileRejected: false);
    }

    private async Task<CloudinaryResponse> SendAsync(
        string action,
        SortedDictionary<string, string> fields,
        byte[]? content,
        CancellationToken cancellationToken)
    {
        fields["timestamp"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        using var form = new MultipartFormDataContent();
        foreach (var (name, value) in fields)
            form.Add(new StringContent(value), name);
        form.Add(new StringContent(cloudinary.ApiKey), "api_key");
        form.Add(new StringContent(Sign(fields)), "signature");
        if (content != null)
            form.Add(new ByteArrayContent(content), "file", "file");

        try
        {
            // PDF files are also stored as images.
            using var response = await http.PostAsync(
                $"https://api.cloudinary.com/v1_1/{Uri.EscapeDataString(cloudinary.CloudName)}/image/{action}",
                form, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Cloudinary {Action} failed with {StatusCode}: {Body}",
                    action, (int)response.StatusCode, body.Length > 500 ? body[..500] : body);
                throw new StorageException(
                    $"Cloudinary {action} failed with {(int)response.StatusCode}",
                    fileRejected: content != null && response.StatusCode == HttpStatusCode.BadRequest);
            }

            return JsonSerializer.Deserialize<CloudinaryResponse>(body, JsonOptions) ?? new();
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException ||
            exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Cloudinary {Action} failed", action);
            throw new StorageException($"Cloudinary {action} failed", fileRejected: false, exception);
        }
    }

    private string Sign(SortedDictionary<string, string> fields) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            string.Join('&', fields.Select(field => $"{field.Key}={field.Value}")) + cloudinary.ApiSecret)));

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private sealed record CloudinaryResponse(
        string? PublicId = null, string? SecureUrl = null, int? Width = null, int? Height = null, string? Result = null);
}
