using Jobs.Application.Interfaces;
using Jobs.Application.Imports;
using Jobs.Application.Services;
using Jobs.Domain.Entities;
using Jobs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("job_api")]
public sealed class JobCleanupTests(host_job host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => host.StopWorkerAsync();

    [Fact]
    public async Task Deletes_expired_terminal_jobs_and_completed_file()
    {
        var now = DateTime.UtcNow;
        const string fileKey = "expired-export.csv";
        var filePath = Path.Combine(host.StoragePath, fileKey);
        Directory.CreateDirectory(host.StoragePath);
        await File.WriteAllTextAsync(filePath, "export");

        var expiredCompleted = new JobEntity
        {
            JobType = JobType.Export,
            RequestedBy = 42,
            Status = JobStatus.Completed,
            FileKey = fileKey,
            CompletedAt = now.AddHours(-25)
        };
        var expiredFailed = new JobEntity
        {
            JobType = JobType.Export,
            RequestedBy = 42,
            Status = JobStatus.Failed,
            CompletedAt = now.AddHours(-25)
        };
        var recentCompleted = new JobEntity
        {
            JobType = JobType.Export,
            RequestedBy = 42,
            Status = JobStatus.Completed,
            CompletedAt = now.AddHours(-23)
        };
        var pending = new JobEntity
        {
            JobType = JobType.Export,
            RequestedBy = 42,
            Status = JobStatus.Pending,
            CompletedAt = now.AddHours(-25)
        };

        await using (var scope = host.Host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
            db.Jobs.AddRange(expiredCompleted, expiredFailed, recentCompleted, pending);
            await db.SaveChangesAsync();
        }

        await using (var scope = host.Host.Services.CreateAsyncScope())
        {
            var cleanup = scope.ServiceProvider.GetRequiredService<IJobService>();
            Assert.Equal(2, await cleanup.CleanupAsync());
        }

        await using var verificationScope = host.Host.Services.CreateAsyncScope();
        var verificationDb = verificationScope.ServiceProvider.GetRequiredService<JobsDbContext>();
        var remainingIds = await verificationDb.Jobs.Select(job => job.Id).ToListAsync();
        Assert.DoesNotContain(expiredCompleted.Id, remainingIds);
        Assert.DoesNotContain(expiredFailed.Id, remainingIds);
        Assert.Contains(recentCompleted.Id, remainingIds);
        Assert.Contains(pending.Id, remainingIds);
        Assert.False(File.Exists(filePath));
    }

    [Fact]
    public async Task Deletes_expired_import_files_parts_and_attached_upload_metadata()
    {
        Directory.CreateDirectory(host.ImportStoragePath);
        const long uploadId = 91_234_567;
        var sourceKey = $"{uploadId}.csv";
        const string reportKey = "41.import-errors.csv";
        await File.WriteAllTextAsync(Path.Combine(host.ImportStoragePath, sourceKey), "source");
        await File.WriteAllTextAsync(Path.Combine(host.ImportStoragePath, reportKey), "report");
        await File.WriteAllTextAsync(Path.Combine(host.ImportStoragePath, "41-0.import-errors.part"), "part");
        await File.WriteAllTextAsync(
            Path.Combine(host.ImportStoragePath, "41-1.import-errors.part.partial"), "partial");

        var request = new CreateImportJob(
            uploadId,
            "roles",
            "csv",
            ImportMode.Continue,
            1,
            sourceKey,
            "roles.csv",
            6,
            new string('A', 64));
        var job = new JobEntity
        {
            Id = 41,
            JobType = JobType.Import,
            RequestedBy = 42,
            RequestJson = System.Text.Json.JsonSerializer.Serialize(request),
            Status = JobStatus.Completed,
            FileKey = reportKey,
            ResultJson = new ImportCheckpoint(1, 1, 1, 0, 0, 0).Serialize(),
            CompletedAt = DateTime.UtcNow.AddHours(-25)
        };
        var upload = new ImportUploadEntity
        {
            Id = uploadId,
            RequestedBy = 42,
            ResourceType = "roles",
            Format = "csv",
            OriginalFileName = "roles.csv",
            ContentType = "text/csv",
            PartialFileKey = $"{uploadId}.upload.partial",
            FileKey = sourceKey,
            DeclaredSize = 6,
            UploadedSize = 6,
            Sha256 = new string('A', 64),
            JobId = job.Id,
            Status = ImportUploadStatus.Sealed
        };

        await using (var scope = host.Host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
            db.Jobs.Add(job);
            db.ImportUploads.Add(upload);
            await db.SaveChangesAsync();
        }
        await using (var scope = host.Host.Services.CreateAsyncScope())
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<IJobService>().CleanupAsync());

        await using var verification = host.Host.Services.CreateAsyncScope();
        var verificationDb = verification.ServiceProvider.GetRequiredService<JobsDbContext>();
        Assert.False(await verificationDb.Jobs.AnyAsync(item => item.Id == job.Id));
        Assert.False(await verificationDb.ImportUploads.AnyAsync(item => item.Id == uploadId));
        Assert.Empty(Directory.GetFiles(host.ImportStoragePath));
    }

    [Fact]
    public async Task Deletes_abandoned_upload_metadata_partial_and_final_files()
    {
        Directory.CreateDirectory(host.ImportStoragePath);
        const long uploadId = 91_234_568;
        var partialKey = $"{uploadId}.upload.partial";
        var finalKey = $"{uploadId}.csv";
        await File.WriteAllTextAsync(Path.Combine(host.ImportStoragePath, partialKey), "partial");
        await File.WriteAllTextAsync(Path.Combine(host.ImportStoragePath, finalKey), "final");
        var staleAt = DateTime.UtcNow.AddHours(-48);
        var upload = new ImportUploadEntity
        {
            Id = uploadId,
            RequestedBy = 42,
            ResourceType = "roles",
            Format = "csv",
            OriginalFileName = "roles.csv",
            ContentType = "text/csv",
            PartialFileKey = partialKey,
            DeclaredSize = 7,
            UploadedSize = 7,
            Status = ImportUploadStatus.Uploaded,
            CreatedAt = staleAt,
            UpdatedAt = staleAt
        };

        await using (var scope = host.Host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
            db.ImportUploads.Add(upload);
            await db.SaveChangesAsync();
        }

        await using (var scope = host.Host.Services.CreateAsyncScope())
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<IJobService>().CleanupAsync());

        await using var verification = host.Host.Services.CreateAsyncScope();
        var verificationDb = verification.ServiceProvider.GetRequiredService<JobsDbContext>();
        Assert.False(await verificationDb.ImportUploads.AnyAsync(item => item.Id == uploadId));
        Assert.False(File.Exists(Path.Combine(host.ImportStoragePath, partialKey)));
        Assert.False(File.Exists(Path.Combine(host.ImportStoragePath, finalKey)));
    }
}
