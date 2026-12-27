using Jobs.Application.Configurations;
using Jobs.Domain.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Jobs.Infrastructure.Exports;

public sealed class ExportFileStore(IOptions<JobsOptions> options, IHostEnvironment environment) : IExportFileStore
{
    private readonly string root = Path.GetFullPath(options.Value.StoragePath, environment.ContentRootPath);

    public string GetPath(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key != Path.GetFileName(key) || key.Contains('\\') || key.Contains('/') || key is "." or "..")
            throw new InvalidOperationException("Invalid export file key.");
        Directory.CreateDirectory(root);
        return Path.Combine(root, key);
    }

    public Stream Create(string key) => new FileStream(GetPath(key), FileMode.CreateNew, FileAccess.Write,
        FileShare.None, 65536, FileOptions.Asynchronous | FileOptions.SequentialScan);

    public Stream OpenRead(string key) => new FileStream(GetPath(key), FileMode.Open, FileAccess.Read,
        FileShare.Read, 65536, FileOptions.Asynchronous | FileOptions.SequentialScan);

    public bool Exists(string key) => File.Exists(GetPath(key));

    public long GetLength(string key) => new FileInfo(GetPath(key)).Length;

    public void Move(string sourceKey, string destinationKey) =>
        File.Move(GetPath(sourceKey), GetPath(destinationKey));

    public void Delete(string key) => File.Delete(GetPath(key));
}
