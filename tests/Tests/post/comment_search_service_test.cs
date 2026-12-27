using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Post.Domain.Entities;
using Post.Infrastructure.Persistence;
using Post.Infrastructure.Sinks;
using Post.Infrastructure.Sinks.Avro;

namespace Tests;

public sealed class comment_search_service_test
{
    [Fact]
    public void maps_reporting_fields_to_enriched_payload()
    {
        var createdAt = DateTime.UtcNow.AddMinutes(-1);
        var updatedAt = DateTime.UtcNow;
        var comment = new CommentEntity
        {
            Id = 11,
            PostId = 22,
            Content = "content",
            Status = "approved",
            CreatedAt = createdAt,
            UpdatedAt = updatedAt
        };

        var result = Map(comment, CommentActionType.Update);

        Assert.Equal(11, result.Id);
        Assert.Equal(22, result.PostId);
        Assert.Equal("approved", result.Status);
        Assert.Equal(createdAt.Ticks, result.CreatedAt);
        Assert.Equal(updatedAt.Ticks, result.UpdatedAt);
        Assert.Equal(CommentActionType.Update, result.ActionType);
    }

    [Fact]
    public void preserves_init_action_type()
    {
        var now = DateTime.UtcNow;
        var comment = new CommentEntity
        {
            Id = 33,
            PostId = 44,
            Content = "content",
            Status = "pending",
            CreatedAt = now,
            UpdatedAt = now
        };

        var result = Map(comment, CommentActionType.Init);

        Assert.Equal(CommentActionType.Init, result.ActionType);
    }

    [Fact]
    public async Task deleted_cdc_event_emits_enriched_tombstone()
    {
        await using var db = new PostDbContext(
            new DbContextOptionsBuilder<PostDbContext>().Options);
        var service = new CommentSearchService(db);

        var result = Assert.Single(await service.GetAggregateDataAsync(new CommentCdcEvent
        {
            Id = 55,
            IsDeleted = true,
            ActionType = CommentActionType.Update
        }));

        Assert.Equal(55, result.Key.Id);
        Assert.Null(result.Value);
    }

    [Fact]
    public void latest_event_for_same_comment_wins_within_batch()
    {
        var deleteThenRestore = LatestEvents(
            new CommentCdcEvent { Id = 77, IsDeleted = true, ActionType = CommentActionType.Update },
            new CommentCdcEvent { Id = 77, IsDeleted = false, ActionType = CommentActionType.Update });
        var restoreThenDelete = LatestEvents(
            new CommentCdcEvent { Id = 88, IsDeleted = false, ActionType = CommentActionType.Update },
            new CommentCdcEvent { Id = 88, IsDeleted = true, ActionType = CommentActionType.Update });

        Assert.False(Assert.Single(deleteThenRestore).IsDeleted);
        Assert.True(Assert.Single(restoreThenDelete).IsDeleted);
    }

    private static CommentSearch Map(CommentEntity comment, CommentActionType actionType)
    {
        var method = typeof(CommentSearchService).GetMethod(
            "MapComment",
            BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("CommentSearchService.MapComment was not found.");

        return Assert.IsType<CommentSearch>(method.Invoke(null, [comment, actionType]));
    }

    private static CommentCdcEvent[] LatestEvents(params CommentCdcEvent[] events)
    {
        var method = typeof(CommentSearchService).GetMethod(
            "LatestEvents",
            BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("CommentSearchService.LatestEvents was not found.");

        return Assert.IsType<CommentCdcEvent[]>(method.Invoke(null, [events]));
    }
}
