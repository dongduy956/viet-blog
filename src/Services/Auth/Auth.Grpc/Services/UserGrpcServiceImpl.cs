using Auth.Application.Interfaces;
using Auth.Application.Services;
using Contracts.Common;
using Contracts.Protos.Auth;
using Contracts.Results;
using Grpc.Core;

namespace Auth.Grpc.Services;

public class UserGrpcServiceImpl(
    IUserService userService,
    ICurrentUser currentUser,
    AccessGuard guard)
    : UserGrpcService.UserGrpcServiceBase
{
    public override async Task<UserDetail> GetUser(
        UserLookup request,
        ServerCallContext context)
    {
        var result = await userService.GetByIdAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PublicUserProfileMessage> GetPublicUser(
        PublicUserLookup request,
        ServerCallContext context)
    {
        var result = await userService.GetPublicAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PublicUserCatalog> ListPublicUsers(
        PublicUserQuery request,
        ServerCallContext context)
    {
        var result = await userService.ListPublicAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<UserDetail> GetCurrentUser(
        CurrentUserParams request,
        ServerCallContext context)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId <= 0)
            return ServiceResult<UserDetail>
                .Failure(ServiceError.Unauthorized())
                .ToGrpcResponse(response => response);

        var result = await userService.GetByIdAsync(
            new UserLookup { Id = currentUser.UserId },
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<UpdatedUser> UpdateCurrentUser(
        CurrentUserUpdate request,
        ServerCallContext context)
    {
        var result = await userService.UpdateCurrentAsync(
            request,
            currentUser.UserId,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<UserFollowResult> FollowUser(
        UserFollowTarget request,
        ServerCallContext context)
    {
        var result = await userService.FollowAsync(
            request,
            currentUser.UserId,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<UserFollowResult> UnfollowUser(
        UserFollowTarget request,
        ServerCallContext context)
    {
        var result = await userService.UnfollowAsync(
            request,
            currentUser.UserId,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<FollowingSummary> GetFollowingUserIds(
        FollowingSummaryQuery request,
        ServerCallContext context)
    {
        var result = await userService.GetFollowingIdsAsync(
            request,
            currentUser.UserId,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PublicUserCatalog> ListFollowers(
        FollowerQuery request,
        ServerCallContext context)
    {
        var result = await userService.ListFollowersAsync(
            request,
            currentUser.UserId,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PublicUserCatalog> ListFollowingUsers(
        FollowingQuery request,
        ServerCallContext context)
    {
        var result = await userService.ListFollowingAsync(
            request,
            currentUser.UserId,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<CreatedUser> CreateUser(
        UserCreation request,
        ServerCallContext context)
    {
        // The avatar belongs to whoever is signed in, whatever the request says.
        request.ActorId = currentUser.UserId;
        var result = await userService.CreateAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<UpdatedUser> UpdateUser(
        UserUpdate request,
        ServerCallContext context)
    {
        if (!await guard.MayChangeUsersAsync([request.Id], context.CancellationToken))
            return ServiceResult<UpdatedUser>.Failure(AccessGuard.FullAccessRequired).ToGrpcResponse(response => response);
        if (!await guard.MayChangeEmailAsync(request.Id, request.Email, context.CancellationToken))
            return ServiceResult<UpdatedUser>.Failure(AccessGuard.StrongerAccount).ToGrpcResponse(response => response);

        request.ActorId = currentUser.UserId;
        var result = await userService.UpdateAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<DeleteUserResult> DeleteUser(
        UserLookup request,
        ServerCallContext context)
    {
        if (!await guard.MayChangeUsersAsync([request.Id], context.CancellationToken))
            return ServiceResult<DeleteUserResult>.Failure(AccessGuard.FullAccessRequired).ToGrpcResponse(response => response);

        var result = await userService.DeleteAsync(
            request,
            currentUser.UserId,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<UserCatalog> GetUsers(
        UserParams request,
        ServerCallContext context)
    {
        var result = await userService.ListAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<BatchDeletionResult> DeleteUsers(
        BatchDeletion request,
        ServerCallContext context)
    {
        if (!await guard.MayChangeUsersAsync(request.Ids, context.CancellationToken))
            return ServiceResult<BatchDeletionResult>.Failure(AccessGuard.FullAccessRequired).ToGrpcResponse(response => response);

        var result = await userService.DeleteManyAsync(
            request,
            currentUser.UserId,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<UpdatedUser> UpsertRoles(
        UserRoleUpsert request,
        ServerCallContext context)
    {
        // The route asks for update rights on users; handing out rights needs update rights on roles as well.
        if (!currentUser.HasPermission("roles:4"))
            return ServiceResult<UpdatedUser>.Failure(ServiceError.Forbidden()).ToGrpcResponse(response => response);
        if (!await guard.MayChangeUsersAsync([request.UserId], context.CancellationToken) ||
            !await guard.MayChangeRolesAsync(request.RoleIds, context.CancellationToken))
            return ServiceResult<UpdatedUser>.Failure(AccessGuard.FullAccessRequired).ToGrpcResponse(response => response);
        if (!await guard.MayGiveRolesAsync(request.UserId, request.RoleIds, context.CancellationToken))
            return ServiceResult<UpdatedUser>.Failure(AccessGuard.NotHeld).ToGrpcResponse(response => response);

        var result = await userService.UpsertRolesAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }
}

