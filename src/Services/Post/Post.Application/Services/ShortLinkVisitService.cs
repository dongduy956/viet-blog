using System.Linq.Expressions;
using Contracts.Common;
using Contracts.Protos.Post;
using Contracts.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Post.Application.Interfaces;
using Post.Application.ShortLinks;
using Post.Domain.Entities;
using Post.Domain.Interfaces;

namespace Post.Application.Services;

public sealed class ShortLinkVisitService(
    IPostUnitOfWork uow,
    IExportRelationResolver relations,
    ILogger<ShortLinkVisitService> logger) : IShortLinkVisitService
{
    internal const int MaxCodeAttempts = 5;

    internal static Expression<Func<PostEntity, bool>> IsPublic(DateTime now) => post =>
        post.Status == "published" && post.PublishedAt != null && post.PublishedAt <= now && post.DeletedAt == null;

    public async Task<ServiceResult<ShortLinkOutcome>> OpenAsync(
        ShortLinkVisit request,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var (link, url, refusal) = await FindAsync(request.Code, now, cancellationToken);
        if (refusal != null) return Outcome(refusal);
        if (link!.PasswordHash != null) return Outcome("password");

        if (!request.SkipCount) await CountAsync(link, request.Referrer, request.UserAgent, request.Host, now);
        return Outcome("redirect", url);
    }

    public async Task<ServiceResult<ShortLinkOutcome>> UnlockAsync(
        ShortLinkUnlock request,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var (link, url, refusal) = await FindAsync(request.Code, now, cancellationToken);
        if (refusal != null) return Outcome(refusal);

        if (link!.PasswordHash != null)
        {
            // The attempt is taken before the password is checked. Counting afterwards would let
            // many simultaneous guesses through.
            if (!await uow.ShortLinks.ReserveUnlockAsync(link.Id, now, cancellationToken)) return Outcome("locked");
            var password = ShortLinkService.NormalizePassword(request.Password);
            if (password.Length > ShortLinkService.MaxPasswordLength || !PasswordHasher.Verify(password, link.PasswordHash))
                return Outcome("wrong_password");
            await uow.ShortLinks.ReleaseUnlockAsync(link.Id, CancellationToken.None);
        }

        await CountAsync(link, request.Referrer, request.UserAgent, request.Host, now);
        return Outcome("redirect", url);
    }

    public async Task<ServiceResult<SharedLink>> ShareAsync(
        ShareTarget request,
        CancellationToken cancellationToken = default)
    {
        if (request.PostId > 0 == request.AuthorId > 0)
            return ServiceResult<SharedLink>.Failure(
                ServiceError.Validation("Choose one post or one author to share.", code: "invalid_share_target"));

        var (type, id) = request.PostId > 0 ? ("post", request.PostId) : ("author", request.AuthorId);
        if (type == "post" && !await uow.Posts.Query().Where(IsPublic(DateTime.UtcNow))
                .AnyAsync(post => post.Id == id, cancellationToken))
            return TargetNotFound();

        for (var attempt = 0; attempt < MaxCodeAttempts; attempt++)
        {
            var existing = await uow.ShortLinks.Query().AsNoTracking()
                .Where(link => link.IsShared && link.TargetType == type && link.TargetId == id)
                .Select(link => new { link.Code, link.IsActive })
                .SingleOrDefaultAsync(cancellationToken);
            if (existing != null)
                return existing.IsActive
                    ? ServiceResult<SharedLink>.Success(new SharedLink { Code = existing.Code })
                    : ServiceResult<SharedLink>.Failure(
                        ServiceError.Conflict("The short link of this page is turned off.", "short_link_disabled"));

            if (type == "author")
            {
                var names = await relations.GetUserNamesAsync([id], cancellationToken);
                if (string.IsNullOrWhiteSpace(names.GetValueOrDefault(id))) return TargetNotFound();
            }

            var now = DateTime.UtcNow;
            var created = new ShortLinkEntity
            {
                Code = ShortLinkCodes.Create(),
                TargetType = type,
                TargetId = id,
                IsShared = true,
                CreatedAt = now,
                UpdatedAt = now
            };
            // False when another reader shared the same page first. The next round finds their link.
            if (await uow.ShortLinks.TryAddAsync(created, cancellationToken))
                return ServiceResult<SharedLink>.Success(new SharedLink { Code = created.Code });
        }

        return ServiceResult<SharedLink>.Failure(
            ServiceError.Internal("Could not create a short link.", "short_link_code_exhausted"));
    }

    private async Task<(ShortLinkEntity? Link, string Url, string? Refusal)> FindAsync(
        string rawCode,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var code = ShortLinkCodes.Normalize(rawCode);
        var link = ShortLinkCodes.IsValid(code)
            ? await uow.ShortLinks.Query().AsNoTracking()
                .SingleOrDefaultAsync(item => item.Code == code, cancellationToken)
            : null;
        if (link == null) return (null, string.Empty, "not_found");
        if (!link.IsActive) return (link, string.Empty, "disabled");
        if (link.ExpiresAt <= now) return (link, string.Empty, "expired");

        var target = link.TargetType switch
        {
            "post" => await uow.Posts.Query().Where(IsPublic(now)).Where(post => post.Id == link.TargetId)
                .Select(post => "/posts/" + post.Slug).SingleOrDefaultAsync(cancellationToken),
            "author" => $"/authors/{link.TargetId}",
            _ => link.TargetUrl
        };
        return string.IsNullOrEmpty(target)
            ? (link, string.Empty, "unavailable")
            : (link, ShortLinkTargets.WithCampaign(target, link.UtmSource, link.UtmMedium, link.UtmCampaign), null);
    }

    private async Task CountAsync(ShortLinkEntity link, string referrer, string userAgent, string host, DateTime now)
    {
        if (ShortLinkVisitors.IsAutomated(userAgent)) return;
        try
        {
            // The visitor is on their way, so leaving early must not lose the count.
            await uow.ShortLinks.RecordClickAsync(link.Id, ShortLinkVisitors.Day(now),
                ShortLinkVisitors.Source(referrer, userAgent, host), ShortLinkVisitors.Device(userAgent), now,
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Could not count a visit of short link {ShortLinkId}", link.Id);
        }
    }

    private static ServiceResult<ShortLinkOutcome> Outcome(string state, string url = "") =>
        ServiceResult<ShortLinkOutcome>.Success(new ShortLinkOutcome { State = state, Url = url });

    private static ServiceResult<SharedLink> TargetNotFound() => ServiceResult<SharedLink>.Failure(
        ServiceError.NotFound("This page is not available for sharing.", "share_target_not_found"));
}
