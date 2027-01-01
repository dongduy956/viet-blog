using Contracts.Protos.Auth;
using Contracts.Protos.Imports;
using Contracts.Results;

namespace Auth.Application.Interfaces;

public interface IUserService
{
    Task<ServiceResult<UserDetail>> GetByIdAsync(
        UserLookup request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PublicUserProfileMessage>> GetPublicAsync(
        PublicUserLookup request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PublicUserCatalog>> ListPublicAsync(
        PublicUserQuery request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<UpdatedUser>> UpdateCurrentAsync(
        CurrentUserUpdate request,
        long userId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<UserFollowResult>> FollowAsync(
        UserFollowTarget request,
        long followerId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<UserFollowResult>> UnfollowAsync(
        UserFollowTarget request,
        long followerId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<FollowingSummary>> GetFollowingIdsAsync(
        FollowingSummaryQuery request,
        long followerId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PublicUserCatalog>> ListFollowersAsync(
        FollowerQuery request,
        long userId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PublicUserCatalog>> ListFollowingAsync(
        FollowingQuery request,
        long followerId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<CreatedUser>> CreateAsync(
        UserCreation request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<UpdatedUser>> UpdateAsync(
        UserUpdate request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<DeleteUserResult>> DeleteAsync(
        UserLookup request,
        long actorId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<BatchDeletionResult>> DeleteManyAsync(
        BatchDeletion request,
        long actorId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<UserCatalog>> ListAsync(
        UserParams request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<UpdatedUser>> UpsertRolesAsync(
        UserRoleUpsert request,
        CancellationToken cancellationToken = default);
    Task<ImportBatchResult> ImportAsync(
        UserImportBatch request,
        CancellationToken cancellationToken = default);
    Task<UserReferenceResult> ResolveImportReferencesAsync(
        UserReferenceQuery request,
        CancellationToken cancellationToken = default);
}

