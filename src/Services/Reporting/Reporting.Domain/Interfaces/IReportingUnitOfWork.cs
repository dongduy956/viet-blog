using Contracts.Interfaces;
using Reporting.Domain.Entities;

namespace Reporting.Domain.Interfaces;

public interface IReportingUnitOfWork : IUnitOfWork
{
    IRepository<ReportUserEntity> Users { get; }
    IRepository<ReportRoleEntity> Roles { get; }
    IRepository<ReportPostEntity> Posts { get; }
    IRepository<ReportCommentEntity> Comments { get; }
    IRepository<ReportPostViewEntity> PostViews { get; }
    IRepository<ReportCategoryEntity> Categories { get; }
    IRepository<ReportTagEntity> Tags { get; }
    IRepository<ReportShortLinkClickEntity> ShortLinkClicks { get; }
    IRepository<ReportShortLinkEntity> ShortLinks { get; }
    IRepository<ReportSeriesEntity> Series { get; }
    IRepository<ReportMediaFileEntity> MediaFiles { get; }
    IRepository<ReportNewsletterSubscriptionEntity> NewsletterSubscriptions { get; }
    IRepository<ReportTelegramSubscriptionEntity> TelegramSubscriptions { get; }
    IRepository<ReportBroadcastJobEntity> BroadcastJobs { get; }
}
