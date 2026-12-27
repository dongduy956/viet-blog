using System.Reflection;
using Media.Domain.Entities;
using Media.Infrastructure.Persistence;
using Media.Infrastructure.Sinks;
using Media.Infrastructure.Sinks.Avro;
using Microsoft.EntityFrameworkCore;

namespace Tests;

public sealed class media_file_search_service_test
{
    [Fact]
    public void maps_reporting_fields_to_enriched_payload()
    {
        var createdAt = DateTime.UtcNow;
        var file = new MediaFileEntity
        {
            Id = 11,
            MimeType = "image/png",
            FileSize = 12345,
            AltText = "cover",
            CreatedAt = createdAt
        };

        var result = Map(file, MediaFileActionType.Update);

        Assert.Equal(11, result.Id);
        Assert.Equal("image/png", result.MimeType);
        Assert.Equal(12345, result.FileSize);
        Assert.Equal("cover", result.AltText);
        Assert.Equal(createdAt.Ticks, result.CreatedAt);
        Assert.Equal(MediaFileActionType.Update, result.ActionType);
    }

    [Fact]
    public void preserves_init_action_type_and_null_alt_text()
    {
        var file = new MediaFileEntity
        {
            Id = 12,
            MimeType = "application/pdf",
            FileSize = 456,
            AltText = null,
            CreatedAt = DateTime.UtcNow
        };

        var result = Map(file, MediaFileActionType.Init);

        Assert.Null(result.AltText);
        Assert.Equal(MediaFileActionType.Init, result.ActionType);
    }

    [Fact]
    public async Task deleted_cdc_event_emits_enriched_tombstone()
    {
        await using var db = new MediaDbContext(
            new DbContextOptionsBuilder<MediaDbContext>().Options);
        var service = new MediaFileSearchService(db);

        var result = Assert.Single(await service.GetAggregateDataAsync(new MediaFileCdcEvent
        {
            Id = 55,
            IsDeleted = true,
            ActionType = MediaFileActionType.Update
        }));

        Assert.Equal(55, result.Key.Id);
        Assert.Null(result.Value);
    }

    [Fact]
    public void latest_event_for_same_media_file_wins_within_batch()
    {
        var deleteThenRestore = LatestEvents(
            new MediaFileCdcEvent { Id = 77, IsDeleted = true, ActionType = MediaFileActionType.Update },
            new MediaFileCdcEvent { Id = 77, IsDeleted = false, ActionType = MediaFileActionType.Update });
        var restoreThenDelete = LatestEvents(
            new MediaFileCdcEvent { Id = 88, IsDeleted = false, ActionType = MediaFileActionType.Update },
            new MediaFileCdcEvent { Id = 88, IsDeleted = true, ActionType = MediaFileActionType.Update });

        Assert.False(Assert.Single(deleteThenRestore).IsDeleted);
        Assert.True(Assert.Single(restoreThenDelete).IsDeleted);
    }

    private static MediaFileSearch Map(MediaFileEntity file, MediaFileActionType actionType)
    {
        var method = typeof(MediaFileSearchService).GetMethod(
            "MapFile",
            BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("MediaFileSearchService.MapFile was not found.");

        return Assert.IsType<MediaFileSearch>(method.Invoke(null, [file, actionType]));
    }

    private static MediaFileCdcEvent[] LatestEvents(params MediaFileCdcEvent[] events)
    {
        var method = typeof(MediaFileSearchService).GetMethod(
            "LatestEvents",
            BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("MediaFileSearchService.LatestEvents was not found.");

        return Assert.IsType<MediaFileCdcEvent[]>(method.Invoke(null, [events]));
    }
}
