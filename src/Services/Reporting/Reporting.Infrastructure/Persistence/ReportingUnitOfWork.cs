using Contracts.Interfaces;
using Contracts.Persistence;
using Reporting.Domain.Entities;
using Reporting.Domain.Interfaces;

namespace Reporting.Infrastructure.Persistence;

public sealed class ReportingUnitOfWork : UnitOfWork<ReportingDbContext>, IReportingUnitOfWork
{
    private readonly ReportingDbContext reportingContext;

    public ReportingUnitOfWork(ReportingDbContext context) : base(context)
    {
        reportingContext = context;
        Users = new ReportingRepository<ReportUserEntity>(context);
        Roles = new ReportingRepository<ReportRoleEntity>(context);
        Posts = new ReportingRepository<ReportPostEntity>(context);
        Comments = new ReportingRepository<ReportCommentEntity>(context);
        PostViews = new ReportingRepository<ReportPostViewEntity>(context);
        Categories = new ReportingRepository<ReportCategoryEntity>(context);
        Tags = new ReportingRepository<ReportTagEntity>(context);
        ShortLinkClicks = new ReportingRepository<ReportShortLinkClickEntity>(context);
        ShortLinks = new ReportingRepository<ReportShortLinkEntity>(context);
        Series = new ReportingRepository<ReportSeriesEntity>(context);
        MediaFiles = new ReportingRepository<ReportMediaFileEntity>(context);
        NewsletterSubscriptions = new ReportingRepository<ReportNewsletterSubscriptionEntity>(context);
        TelegramSubscriptions = new ReportingRepository<ReportTelegramSubscriptionEntity>(context);
        BroadcastJobs = new ReportingRepository<ReportBroadcastJobEntity>(context);
    }

    public IRepository<ReportUserEntity> Users { get; }
    public IRepository<ReportRoleEntity> Roles { get; }
    public IRepository<ReportPostEntity> Posts { get; }
    public IRepository<ReportCommentEntity> Comments { get; }
    public IRepository<ReportPostViewEntity> PostViews { get; }
    public IRepository<ReportCategoryEntity> Categories { get; }
    public IRepository<ReportTagEntity> Tags { get; }
    public IRepository<ReportShortLinkClickEntity> ShortLinkClicks { get; }
    public IRepository<ReportShortLinkEntity> ShortLinks { get; }
    public IRepository<ReportSeriesEntity> Series { get; }
    public IRepository<ReportMediaFileEntity> MediaFiles { get; }
    public IRepository<ReportNewsletterSubscriptionEntity> NewsletterSubscriptions { get; }
    public IRepository<ReportTelegramSubscriptionEntity> TelegramSubscriptions { get; }
    public IRepository<ReportBroadcastJobEntity> BroadcastJobs { get; }

    public void ClearTracking() => reportingContext.ChangeTracker.Clear();
}
