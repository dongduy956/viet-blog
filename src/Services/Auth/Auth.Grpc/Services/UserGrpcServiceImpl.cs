using Auth.Application.Interfaces;
using Contracts.Common;
using Contracts.Protos.Auth;
using Contracts.Results;
using Grpc.Core;

namespace Auth.Grpc.Services;

public class UserGrpcServiceImpl(
    IUserService userService,
    ICurrentUser currentUser)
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
        var result = await userService.CreateAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<UpdatedUser> UpdateUser(
        UserUpdate request,
        ServerCallContext context)
    {
        var result = await userService.UpdateAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<DeleteUserResult> DeleteUser(
        UserLookup request,
        ServerCallContext context)
    {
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
        var result = await userService.UpsertRolesAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }
}

