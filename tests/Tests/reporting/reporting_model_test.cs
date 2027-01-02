using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Domain.Entities;
using Reporting.Infrastructure.Persistence;

namespace Tests;

[Collection("reporting_api")]
public sealed class reporting_model_test(host_reporting host)
{
    [Fact]
    public void reporting_model_contains_only_the_fourteen_mirror_tables()
    {
        using var scope = host.Host.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var model = dbContext.GetService<IDesignTimeModel>().Model;

        var tableNames = model.GetEntityTypes()
            .Select(entity => entity.GetTableName())
            .Where(name => name is not null)
            .Select(name => name!)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(new HashSet<string>(StringComparer.Ordinal)
        {
            "report_users",
            "report_roles",
            "report_posts",
            "report_comments",
            "report_post_views",
            "report_categories",
            "report_tags",
            "report_short_links",
            "report_short_link_clicks",
            "report_series",
            "report_media_files",
            "report_newsletter_subscriptions",
            "report_telegram_subscriptions",
            "report_broadcast_jobs"
        }, tableNames);
    }

    [Fact]
    public void every_mirror_entity_has_a_non_generated_long_primary_key()
    {
        using var scope = host.Host.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var model = dbContext.GetService<IDesignTimeModel>().Model;

        var mirrorEntities = model.GetEntityTypes()
            .Where(entity => typeof(IReportEntity).IsAssignableFrom(entity.ClrType))
            .ToArray();

        Assert.Equal(14, mirrorEntities.Length);
        foreach (var entity in mirrorEntities)
        {
            var primaryKey = Assert.Single(entity.FindPrimaryKey()!.Properties);
            Assert.Equal(nameof(IReportEntity.Id), primaryKey.Name);
            Assert.Equal(typeof(long), primaryKey.ClrType);
            Assert.Equal(ValueGenerated.Never, primaryKey.ValueGenerated);
        }
    }

    [Fact]
    public void dashboard_query_indexes_exist_in_model()
    {
        using var scope = host.Host.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var model = dbContext.GetService<IDesignTimeModel>().Model;
        var indexNames = model.GetEntityTypes()
            .SelectMany(entity => entity.GetIndexes())
            .Select(index => index.GetDatabaseName())
            .Where(name => name is not null)
            .ToHashSet(StringComparer.Ordinal);

        var expected = new[]
        {
            "idx_report_users_active_created",
            "idx_report_users_confirmed_created",
            "idx_report_users_last_login",
            "idx_report_roles_dashboard",
            "idx_report_posts_status_created",
            "idx_report_posts_featured_created",
            "idx_report_posts_published",
            "idx_report_comments_status_created",
            "idx_report_comments_post_created",
            "idx_report_post_views_viewed_at",
            "idx_report_categories_active_name",
            "idx_report_tags_active_name",
            "idx_report_short_links_time",
            "idx_report_short_link_clicks_time",
            "idx_report_series_active_title",
            "idx_report_media_mime_created",
            "idx_report_media_created",
            "idx_report_newsletter_active_subscribed",
            "idx_report_telegram_active_subscribed",
            "idx_report_broadcast_status_created",
            "idx_report_broadcast_channel_created",
            "idx_report_broadcast_scheduled"
        };

        Assert.All(expected, name => Assert.Contains(name, indexNames));
    }
}


