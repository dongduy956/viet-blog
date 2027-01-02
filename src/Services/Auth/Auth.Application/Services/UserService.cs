using Auth.Application.Interfaces;
using Auth.Domain.Entities;
using Auth.Domain.Interfaces;
using Auth.Infrastructure.Sinks;
using Contracts.Common;
using Contracts.Protos.Auth;
using Contracts.Protos.Common;
using Contracts.Protos.Imports;
using Contracts.Results;
using Elasticsearch;
using Microsoft.EntityFrameworkCore;

namespace Auth.Application.Services;

public class UserService(
    IAuthUnitOfWork uow,
    IMediaGrpcClientService mediaClient,
    IUserSearchService userSearchService,
    EmailConfirmationSender confirmations) : IUserService
{
    public async Task<ServiceResult<UserDetail>> GetByIdAsync(
        UserLookup request,
        CancellationToken cancellationToken = default)
    {
        var user = await uow.Users.Query()
            .AsNoTracking()
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == request.Id && u.DeletedAt == null, cancellationToken);
        if (user == null)
            return ServiceResult<UserDetail>.Failure(
                ServiceError.NotFound("User not found", "user_not_found"));

        return ServiceResult<UserDetail>.Success(
            await ToUserDetailAsync(user, cancellationToken));
    }

    public async Task<ServiceResult<PublicUserProfileMessage>> GetPublicAsync(
        PublicUserLookup request,
        CancellationToken cancellationToken = default)
    {
        var query = uow.Users.Query().AsNoTracking().Where(user => user.IsActive);
        UserEntity? user = null;

        if (request.Id > 0)
            user = await query.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken);
        else if (!string.IsNullOrWhiteSpace(request.Username))
        {
            var normalized = request.Username.Trim();
            if (long.TryParse(normalized, out var parsedId) && parsedId > 0)
                user = await query.FirstOrDefaultAsync(item => item.Id == parsedId, cancellationToken);
            else
                user = await query.FirstOrDefaultAsync(item => item.Username == normalized, cancellationToken);
        }

        if (user == null)
            return ServiceResult<PublicUserProfileMessage>.Failure(
                ServiceError.NotFound("Author not found", "author_not_found"));

        return ServiceResult<PublicUserProfileMessage>.Success(
            (await ToPublicMessagesAsync([user], cancellationToken)).Single());
    }

    public async Task<ServiceResult<PublicUserCatalog>> ListPublicAsync(
        PublicUserQuery request,
        CancellationToken cancellationToken = default)
    {
        // A bounded profile lookup needs no search index or pagination.
        var limit = Math.Clamp(request.Limit > 0 ? request.Limit : 20, 1, 100);
        if (request.Ids.Count > 0 && request.Ids.Count <= limit &&
            string.IsNullOrWhiteSpace(request.Search) &&
            string.IsNullOrEmpty(request.Before) && string.IsNullOrEmpty(request.After))
        {
            var ids = request.Ids.Where(id => id > 0).Distinct().ToArray();
            var users = await uow.Users.Query().AsNoTracking()
                .Where(user => ids.Contains(user.Id) && user.IsActive && user.DeletedAt == null)
                .OrderByDescending(user => user.CreatedAt).ThenByDescending(user => user.Id)
                .ToListAsync(cancellationToken);
            var response = new PublicUserCatalog { TotalCount = users.Count };
            response.Users.AddRange(await ToPublicMessagesAsync(users, cancellationToken));
            return ServiceResult<PublicUserCatalog>.Success(response);
        }

        return await SearchPublicUsersAsync(
            request.Before,
            request.After,
            request.Limit,
            request.Search,
            request.Ids,
            null,
            cancellationToken);
    }

    public async Task<ServiceResult<UpdatedUser>> UpdateCurrentAsync(
        CurrentUserUpdate request,
        long userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return ServiceResult<UpdatedUser>.Failure(ServiceError.Unauthorized());

        return await UpdateUserAsync(
            userId,
            request.HasEmail ? request.Email : null,
            request.HasUsername ? request.Username : null,
            request.HasDisplayName ? request.DisplayName : null,
            request.HasBio ? request.Bio : null,
            request.AvatarFileContent.Length == 0 ? null : request.AvatarFileContent.ToByteArray(),
            string.IsNullOrWhiteSpace(request.AvatarFileName) ? null : request.AvatarFileName,
            string.IsNullOrWhiteSpace(request.AvatarMimeType) ? null : request.AvatarMimeType,
            null,
            userId,
            cancellationToken);
    }

    public async Task<ServiceResult<UserFollowResult>> FollowAsync(
        UserFollowTarget request,
        long followerId,
        CancellationToken cancellationToken = default)
    {
        if (followerId <= 0)
            return ServiceResult<UserFollowResult>.Failure(ServiceError.Unauthorized());
        if (request.UserId <= 0 || request.UserId == followerId)
            return ServiceResult<UserFollowResult>.Failure(
                ServiceError.Validation("Cannot follow this user", "userId", "invalid_follow_target"));

        var targetExists = await uow.Users.Query().AsNoTracking()
            .AnyAsync(user => user.Id == request.UserId && user.IsActive, cancellationToken);
        if (!targetExists)
            return ServiceResult<UserFollowResult>.Failure(
                ServiceError.NotFound("User not found", "user_not_found"));

        var existing = await uow.UserFollows.Query()
            .FirstOrDefaultAsync(
                item => item.FollowerId == followerId && item.FollowingId == request.UserId,
                cancellationToken);
        if (existing != null)
            return ServiceResult<UserFollowResult>.Success(new UserFollowResult { Success = true });

        await uow.UserFollows.AddAsync(new UserFollowEntity
        {
            FollowerId = followerId,
            FollowingId = request.UserId,
            CreatedAt = DateTime.UtcNow
        }, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<UserFollowResult>.Success(new UserFollowResult { Success = true });
    }

    public async Task<ServiceResult<UserFollowResult>> UnfollowAsync(
        UserFollowTarget request,
        long followerId,
        CancellationToken cancellationToken = default)
    {
        if (followerId <= 0)
            return ServiceResult<UserFollowResult>.Failure(ServiceError.Unauthorized());
        if (request.UserId <= 0)
            return ServiceResult<UserFollowResult>.Failure(
                ServiceError.Validation("Invalid user", "userId", "invalid_follow_target"));
        var existing = await uow.UserFollows.Query()
            .FirstOrDefaultAsync(
                item => item.FollowerId == followerId && item.FollowingId == request.UserId,
                cancellationToken);
        if (existing == null)
            return ServiceResult<UserFollowResult>.Success(new UserFollowResult { Success = true });

        await uow.UserFollows.DeleteAsync(existing, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<UserFollowResult>.Success(new UserFollowResult { Success = true });
    }

    public async Task<ServiceResult<FollowingSummary>> GetFollowingIdsAsync(
        FollowingSummaryQuery request,
        long followerId,
        CancellationToken cancellationToken = default)
    {
        if (followerId <= 0)
            return ServiceResult<FollowingSummary>.Failure(ServiceError.Unauthorized());

        var ids = await uow.UserFollows.Query().AsNoTracking()
            .Where(item => item.FollowerId == followerId && item.Following.IsActive)
            .OrderByDescending(item => item.CreatedAt)
            .Select(item => item.FollowingId)
            .ToListAsync(cancellationToken);
        var response = new FollowingSummary();
        response.UserIds.AddRange(ids);
        return ServiceResult<FollowingSummary>.Success(response);
    }

    public async Task<ServiceResult<PublicUserCatalog>> ListFollowingAsync(
        FollowingQuery request,
        long followerId,
        CancellationToken cancellationToken = default)
    {
        if (followerId <= 0)
            return ServiceResult<PublicUserCatalog>.Failure(ServiceError.Unauthorized());
        return await SearchPublicUsersAsync(
            request.Before,
            request.After,
            request.Limit,
            null,
            null,
            followerId,
            cancellationToken);
    }

    public async Task<ServiceResult<PublicUserCatalog>> ListFollowersAsync(
        FollowerQuery request,
        long userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return ServiceResult<PublicUserCatalog>.Failure(ServiceError.Unauthorized());

        var limit = Math.Clamp(request.Limit > 0 ? request.Limit : 20, 1, 100);
        var follows = uow.UserFollows.Query().AsNoTracking()
            .Where(follow => follow.FollowingId == userId && follow.Follower.IsActive && follow.Follower.DeletedAt == null);
        var users = await follows
            .OrderByDescending(follow => follow.CreatedAt).ThenBy(follow => follow.FollowerId)
            .Take(limit).Select(follow => follow.Follower).ToListAsync(cancellationToken);
        var response = new PublicUserCatalog { TotalCount = await follows.LongCountAsync(cancellationToken) };
        response.Users.AddRange(await ToPublicMessagesAsync(users, cancellationToken));
        return ServiceResult<PublicUserCatalog>.Success(response);
    }

    private async Task<ServiceResult<PublicUserCatalog>> SearchPublicUsersAsync(
        string before,
        string after,
        int requestedLimit,
        string? search,
        IEnumerable<long>? requestedUserIds,
        long? followerId,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(before) && !string.IsNullOrEmpty(after))
            return ServiceResult<PublicUserCatalog>.Failure(
                ServiceError.Validation("Use either before or after, not both.", "before", "invalid_cursor"));
        var limit = Math.Clamp(requestedLimit > 0 ? requestedLimit : 20, 1, 100);
        var hasAfter = !string.IsNullOrEmpty(after);
        var hasBefore = !string.IsNullOrEmpty(before);
        var filters = new List<object> { ElasticsearchQuery.Term("isActive", true) };
        var must = new List<object>();
        var requestedIds = requestedUserIds?.Distinct().ToArray() ?? [];
        if (requestedIds.Length > 0)
            filters.Add(ElasticsearchQuery.Terms("id", requestedIds));
        if (!string.IsNullOrWhiteSpace(search))
            must.Add(ElasticsearchQuery.MultiMatch(search.Trim(),
                ["username", "displayName", "bio"], type: "bool_prefix"));

        var sort = new List<object>();
        if (followerId.HasValue)
        {
            var followerFilter = ElasticsearchQuery.Term("followers.userId", followerId.Value);
            filters.Add(ElasticsearchQuery.Nested("followers", followerFilter, "none"));
            sort.Add(BuildSearchSort("followers.createdAt", hasBefore, "followers", followerFilter, "max"));
        }
        else
            sort.Add(BuildSearchSort("createdAt", hasBefore));
        sort.Add(BuildSearchSort("id", hasBefore));

        var cursor = hasAfter ? after : before;
        CursorPayload? cursorPayload = null;
        if (!string.IsNullOrEmpty(cursor) && !TryDecodeCursor(cursor, out cursorPayload))
            return ServiceResult<PublicUserCatalog>.Failure(
                ServiceError.Validation("Invalid pagination cursor.", "before", "invalid_cursor"));
        var baseQuery = ElasticsearchQuery.Bool(must: must, filter: filters);
        var query = cursorPayload == null
            ? baseQuery
            : ElasticsearchQuery.Bool(
                must: [baseQuery],
                filter: [BuildPublicUserCursorQuery(cursorPayload, hasBefore, followerId)]);
        var totalCount = cursorPayload == null
            ? 0
            : (await userSearchService.SearchAsync(new
            {
                size = 0,
                track_total_hits = true,
                query = baseQuery
            }, cancellationToken: cancellationToken)).Total;
        var searchResult = await userSearchService.SearchAsync(new
        {
            size = limit + 1,
            track_total_hits = true,
            _source = false,
            query,
            sort
        }, cancellationToken: cancellationToken);
        if (cursorPayload == null)
            totalCount = searchResult.Total;
        var ids = searchResult.Ids.ToList();
        var usersById = await uow.Users.Query().AsNoTracking()
            .Where(user => ids.Contains(user.Id)).ToDictionaryAsync(user => user.Id, cancellationToken);
        var followDates = followerId.HasValue
            ? await uow.UserFollows.Query().AsNoTracking()
                .Where(follow => follow.FollowerId == followerId.Value && ids.Contains(follow.FollowingId))
                .ToDictionaryAsync(follow => follow.FollowingId, follow => follow.CreatedAt, cancellationToken)
            : [];
        var items = new List<PublicUserSearchItem>();
        foreach (var id in ids)
        {
            if (!usersById.TryGetValue(id, out var user) || !user.IsActive) continue;
            var sortAt = user.CreatedAt;
            if (followerId.HasValue && !followDates.TryGetValue(id, out sortAt)) continue;
            items.Add(new PublicUserSearchItem(user, sortAt));
        }

        string EncodeUserCursor(PublicUserSearchItem item) => CursorHelper.Encode(new CursorPayload
        {
            CreatedAtTicks = item.SortAt.Ticks,
            LastId = item.User.Id
        });
        var page = CursorPagination.ProcessPage(items, limit, hasAfter, hasBefore,
            EncodeUserCursor, reverse: hasBefore);
        var users = page.Items.Select(item => item.User).ToList();
        var response = new PublicUserCatalog
        {
            Before = page.BeforeCursor ?? string.Empty,
            After = page.AfterCursor ?? string.Empty,
            TotalCount = totalCount
        };
        response.Users.AddRange(await ToPublicMessagesAsync(users, cancellationToken));
        return ServiceResult<PublicUserCatalog>.Success(response);
    }

    private static object BuildSearchSort(
        string field,
        bool reverse,
        string? nestedPath = null,
        object? nestedFilter = null,
        string? mode = null)
    {
        var options = new Dictionary<string, object?> { ["order"] = reverse ? "asc" : "desc" };
        if (mode != null) options["mode"] = mode;
        if (nestedPath != null)
            options["nested"] = new { path = nestedPath, filter = nestedFilter };
        return new Dictionary<string, object?> { [field] = options };
    }

    private static object BuildPublicUserCursorQuery(
        CursorPayload cursor,
        bool reverse,
        long? followerId)
    {
        object WrapPrimary(object query)
        {
            if (!followerId.HasValue) return query;
            return ElasticsearchQuery.Nested("followers", ElasticsearchQuery.Filter(
                ElasticsearchQuery.Term("followers.userId", followerId.Value), query), "none");
        }

        var primaryField = followerId.HasValue ? "followers.createdAt" : "createdAt";
        var createdAt = new DateTime(cursor.CreatedAtTicks, DateTimeKind.Utc);
        return ElasticsearchQuery.Should(
            WrapPrimary(ElasticsearchQuery.Range(primaryField,
                gt: reverse ? createdAt : null,
                lt: reverse ? null : createdAt)),
            ElasticsearchQuery.Filter(
                WrapPrimary(ElasticsearchQuery.Term(primaryField, createdAt)),
                ElasticsearchQuery.Range("id",
                    gt: reverse ? cursor.LastId : null,
                    lt: reverse ? null : cursor.LastId)));
    }

    private sealed record PublicUserSearchItem(UserEntity User, DateTime SortAt);

    public async Task<ServiceResult<CreatedUser>> CreateAsync(
        UserCreation request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 6)
            return ServiceResult<CreatedUser>.Failure(
                ServiceError.Validation("Password must contain at least 6 characters", "password", "weak_password"));
        if (MissingSignInName(request.Email, request.Username) is { } missing)
            return ServiceResult<CreatedUser>.Failure(missing);
        if (await uow.Users.IsEmailTakenAsync(request.Email, cancellationToken))
            return ServiceResult<CreatedUser>.Failure(
                ServiceError.Conflict("Email already taken", "email_taken", "email"));
        if (await uow.Users.IsUsernameTakenAsync(request.Username, cancellationToken))
            return ServiceResult<CreatedUser>.Failure(
                ServiceError.Conflict("Username already taken", "username_taken", "username"));

        MediaUploadResult? avatarUpload = null;
        if (request.AvatarFileContent.Length > 0)
        {
            avatarUpload = await mediaClient.UploadAvatarAsync(
                request.AvatarFileContent.ToByteArray(),
                string.IsNullOrWhiteSpace(request.AvatarFileName) ? "avatar.jpg" : request.AvatarFileName,
                string.IsNullOrWhiteSpace(request.AvatarMimeType) ? "image/jpeg" : request.AvatarMimeType,
                request.ActorId,
                cancellationToken);
            if (avatarUpload == null)
                return ServiceResult<CreatedUser>.Failure(
                    ServiceError.FailedPrecondition("Media upload returned no result", "avatar_upload_failed"));
        }

        var user = new UserEntity
        {
            Email = request.Email,
            Username = request.Username,
            DisplayName = request.DisplayName,
            PasswordHash = PasswordHasher.Hash(request.Password),
            Bio = string.IsNullOrEmpty(request.Bio) ? null : request.Bio,
            AvatarMediaId = avatarUpload?.FileId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        user = await uow.Users.AddAsync(user, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<CreatedUser>.Success(
            ToCreatedUser(user, avatarUpload?.Url));
    }

    /// <summary>An account without an e-mail or a username can be opened with an empty sign-in form.</summary>
    internal static ServiceError? MissingSignInName(string email, string username) =>
        string.IsNullOrWhiteSpace(email) ? ServiceError.Validation("Email is required", "email")
        : string.IsNullOrWhiteSpace(username) ? ServiceError.Validation("Username is required", "username")
        : null;

    public Task<ServiceResult<UpdatedUser>> UpdateAsync(
        UserUpdate request,
        CancellationToken cancellationToken = default) =>
        UpdateUserAsync(
            request.Id,
            string.IsNullOrWhiteSpace(request.Email) ? null : request.Email,
            string.IsNullOrWhiteSpace(request.Username) ? null : request.Username,
            string.IsNullOrEmpty(request.DisplayName) ? null : request.DisplayName,
            string.IsNullOrEmpty(request.Bio) ? null : request.Bio,
            request.AvatarFileContent.Length == 0 ? null : request.AvatarFileContent.ToByteArray(),
            string.IsNullOrWhiteSpace(request.AvatarFileName) ? null : request.AvatarFileName,
            string.IsNullOrWhiteSpace(request.AvatarMimeType) ? null : request.AvatarMimeType,
            request.IsActive,
            request.ActorId,
            cancellationToken);

    private async Task<ServiceResult<UpdatedUser>> UpdateUserAsync(
        long id,
        string? email,
        string? username,
        string? displayName,
        string? bio,
        byte[]? avatarFileContent,
        string? avatarFileName,
        string? avatarMimeType,
        bool? isActive,
        long actorId,
        CancellationToken cancellationToken)
    {
        var user = await uow.Users
                            .Where(x => x.Id == id && x.DeletedAt == null)
                            .FirstOrDefaultAsync(cancellationToken);
        if (user == null)
            return ServiceResult<UpdatedUser>.Failure(
                ServiceError.NotFound("User not found", "user_not_found"));

        var emailChanged = false;
        if (email != null && email != user.Email)
        {
            if (await uow.Users.IsEmailTakenAsync(email, cancellationToken))
                return ServiceResult<UpdatedUser>.Failure(
                    ServiceError.Conflict("Email already taken", "email_taken", "email"));
            user.Email = email;
            user.IsEmailConfirmed = false;
            emailChanged = true;
        }
        if (username != null && username != user.Username)
        {
            if (await uow.Users.IsUsernameTakenAsync(username, cancellationToken))
                return ServiceResult<UpdatedUser>.Failure(
                    ServiceError.Conflict("Username already taken", "username_taken", "username"));
            user.Username = username;
        }
        if (displayName != null) user.DisplayName = displayName;
        if (bio != null) user.Bio = bio;
        if (isActive.HasValue) user.IsActive = isActive.Value;

        MediaUploadResult? avatarUpload = null;
        if (avatarFileContent is { Length: > 0 })
        {
            avatarUpload = await mediaClient.UploadAvatarAsync(
                avatarFileContent,
                avatarFileName ?? "avatar.jpg",
                avatarMimeType ?? "image/jpeg",
                actorId,
                cancellationToken);
            if (avatarUpload == null)
                return ServiceResult<UpdatedUser>.Failure(
                    ServiceError.FailedPrecondition("Media upload returned no result", "avatar_upload_failed"));
            user.AvatarMediaId = avatarUpload.FileId;
        }

        user.UpdatedAt = DateTime.UtcNow;
        await uow.Users.UpdateAsync(user, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        if (emailChanged) await confirmations.TrySendAsync(user, cancellationToken);
        var avatarUrl = await GetAvatarUrlAsync(user, cancellationToken, avatarUpload?.Url);
        return ServiceResult<UpdatedUser>.Success(ToUpdatedUser(user, avatarUrl));
    }

    public async Task<ServiceResult<DeleteUserResult>> DeleteAsync(
        UserLookup request,
        long actorId,
        CancellationToken cancellationToken = default)
    {
        if (request.Id == actorId)
            return ServiceResult<DeleteUserResult>.Failure(
                ServiceError.FailedPrecondition(
                    "Cannot delete the currently logged-in account", "cannot_delete_current_user"));

        var user = await uow.Users
                            .Where(x => x.Id == request.Id && x.DeletedAt == null)
                            .FirstOrDefaultAsync(cancellationToken);
        if (user == null)
            return ServiceResult<DeleteUserResult>.Failure(
                ServiceError.NotFound("User not found", "user_not_found"));
        user.DeletedAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;
        await uow.Users.UpdateAsync(user, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<DeleteUserResult>.Success(new DeleteUserResult { Success = true });
    }

    public async Task<ServiceResult<BatchDeletionResult>> DeleteManyAsync(
        BatchDeletion request,
        long actorId,
        CancellationToken cancellationToken = default)
    {
        if (request.Ids.Contains(actorId))
            return ServiceResult<BatchDeletionResult>.Failure(
                ServiceError.FailedPrecondition(
                    "Cannot delete the currently logged-in account", "cannot_delete_current_user"));

        var users = await uow.Users.Query()
            .Where(u => request.Ids.Contains(u.Id) && u.DeletedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var user in users)
        {
            user.DeletedAt = DateTime.UtcNow;
            user.UpdatedAt = DateTime.UtcNow;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<BatchDeletionResult>.Success(new BatchDeletionResult
        {
            DeletedCount = users.Count
        });
    }

    public async Task<ServiceResult<UserCatalog>> ListAsync(
        UserParams request,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(request.Before) && !string.IsNullOrEmpty(request.After))
            return ServiceResult<UserCatalog>.Failure(
                ServiceError.Validation("Use either before or after, not both.", "before", "invalid_cursor"));
        var cursor = !string.IsNullOrEmpty(request.After) ? request.After : request.Before;
        if (!string.IsNullOrEmpty(cursor) && !TryDecodeCursor(cursor, out _))
            return ServiceResult<UserCatalog>.Failure(
                ServiceError.Validation("Invalid pagination cursor.", "before", "invalid_cursor"));

        request = request.Clone();
        request.Limit = Math.Clamp(request.Limit > 0 ? request.Limit : 20, 1, 100);
        var hasAfter = !string.IsNullOrEmpty(request.After);
        var hasBefore = !string.IsNullOrEmpty(request.Before);
        var fetchedRecords = HasFilters(request)
            ? await SearchUsersAsync(request, cancellationToken)
            : await ListUsersFromDatabaseAsync(request, cancellationToken);

        string EncodeUserCursor(UserEntity user) => CursorHelper.Encode(new CursorPayload
        {
            CreatedAtTicks = user.CreatedAt.Ticks,
            LastId = user.Id
        });

        var result = CursorPagination.ProcessPage(fetchedRecords, request.Limit, hasAfter, hasBefore, EncodeUserCursor);

        var avatars = await GetAvatarUrlsAsync(result.Items, cancellationToken);
        var response = new UserCatalog
        {
            Before = result.BeforeCursor ?? string.Empty,
            After = result.AfterCursor ?? string.Empty
        };
        response.Users.AddRange(result.Items.Select(user => ToUserProfileMessage(
            user,
            user.AvatarMediaId.HasValue ? avatars.GetValueOrDefault(user.AvatarMediaId.Value) : null)));
        return ServiceResult<UserCatalog>.Success(response);
    }

    private async Task<List<UserEntity>> SearchUsersAsync(
        UserParams request,
        CancellationToken cancellationToken)
    {
        var searchResult = await userSearchService.SearchAsync(new
        {
            size = request.Limit + 1,
            sort = new object[] { new { createdAt = "desc" }, new { id = "desc" } },
            query = BuildQuery(request)
        }, cancellationToken: cancellationToken);
        var ids = searchResult.Ids.ToList();
        var usersById = await uow.Users.Query()
            .AsNoTracking()
            .Include(user => user.UserRoles)
            .ThenInclude(userRole => userRole.Role)
            .Where(user => ids.Contains(user.Id) && user.DeletedAt == null)
            .ToDictionaryAsync(user => user.Id, cancellationToken);

        return ids
            .Where(usersById.ContainsKey)
            .Select(id => usersById[id])
            .ToList();
    }

    private async Task<List<UserEntity>> ListUsersFromDatabaseAsync(
        UserParams request,
        CancellationToken cancellationToken)
    {
        var query = uow.Users.Query()
            .AsNoTracking()
            .Include(user => user.UserRoles)
            .ThenInclude(userRole => userRole.Role)
            .Where(user => user.DeletedAt == null);
        var cursor = !string.IsNullOrEmpty(request.After) ? request.After : request.Before;

        if (!string.IsNullOrEmpty(cursor))
        {
            var payload = CursorHelper.Decode<CursorPayload>(cursor);
            var createdAt = new DateTime(payload.CreatedAtTicks, DateTimeKind.Utc);

            query = !string.IsNullOrEmpty(request.After)
                ? query.Where(user =>
                    user.CreatedAt < createdAt ||
                    user.CreatedAt == createdAt && user.Id < payload.LastId)
                : query.Where(user =>
                    user.CreatedAt > createdAt ||
                    user.CreatedAt == createdAt && user.Id > payload.LastId);
        }

        return await query
            .OrderByDescending(user => user.CreatedAt)
            .ThenByDescending(user => user.Id)
            .Take(request.Limit + 1)
            .ToListAsync(cancellationToken);
    }

    private static bool HasFilters(UserParams request) =>
        !string.IsNullOrWhiteSpace(request.Search) ||
        request.HasIsActive ||
        request.RoleIds.Count > 0 ||
        request.CreatedAtFrom != null ||
        request.CreatedAtTo != null;

    private static Dictionary<string, object?> BuildQuery(UserParams request)
    {
        var must = new List<object>();
        var filter = new List<object>();
        var cursorQuery = BuildCursorQuery(request.Before, request.After);

        if (!cursorQuery.ContainsKey("match_all"))
            must.Add(cursorQuery);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            must.Add(ElasticsearchQuery.MultiMatch(
                request.Search.Trim(),
                ["email", "username", "displayName", "bio", "roleCodes", "roleNames"],
                type: "bool_prefix",
                @operator: request.MatchAllWords ? "and" : null));
        }

        if (request.HasIsActive)
            filter.Add(ElasticsearchQuery.Term("isActive", request.IsActive));
        if (request.RoleIds.Count > 0)
            filter.Add(ElasticsearchQuery.Terms("roleIds", request.RoleIds));
        if (request.CreatedAtFrom != null || request.CreatedAtTo != null)
        {
            filter.Add(ElasticsearchQuery.Range(
                "createdAt",
                gte: request.CreatedAtFrom?.ToDateTime(),
                lte: request.CreatedAtTo?.ToDateTime()));
        }

        return must.Count == 0 && filter.Count == 0
            ? ElasticsearchQuery.MatchAll()
            : ElasticsearchQuery.Bool(must: must, filter: filter);
    }

    public Task<ImportBatchResult> ImportAsync(
        UserImportBatch request,
        CancellationToken cancellationToken = default) =>
        ImportBatchProtocol.ExecuteAsync(
            request,
            request.Context,
            "users",
            request.Rows.Count,
            uow,
            uow.ImportBatchReceipts,
            (result, token) => ImportRowsAsync(request, result, token),
            cancellationToken);

    public async Task<UserReferenceResult> ResolveImportReferencesAsync(
        UserReferenceQuery request,
        CancellationToken cancellationToken = default)
    {
        var usernames = request.Usernames
            .Select(value => value.Trim())
            .Where(value => value.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(500)
            .ToArray();
        var normalized = usernames.Select(value => value.ToLower()).ToArray();
        var matches = await uow.Users.Query()
            .AsNoTracking()
            .Where(user => normalized.Contains(user.Username.ToLower()))
            .Select(user => new { user.Id, user.Username })
            .ToListAsync(cancellationToken);
        var found = matches.ToDictionary(user => user.Username, StringComparer.OrdinalIgnoreCase);
        var response = new UserReferenceResult
        {
            Result = new ResponseResult { Success = true, StatusCode = 200 },
            RequesterMayPublish = await uow.RolePermissions.HasFullAccessAsync(request.RequestedBy, cancellationToken) ||
                PermissionChecker.HasPermission(
                    $"posts:{(await uow.RolePermissions.GetPermissionMaskByUserIdAsync(
                        request.RequestedBy, cancellationToken)).GetValueOrDefault("posts")}", "posts", 16)
        };
        response.Users.AddRange(matches.Select(user => new UserReference
        {
            Username = user.Username,
            UserId = user.Id
        }));
        response.MissingUsernames.AddRange(usernames.Where(username => !found.ContainsKey(username)));
        return response;
    }

    private async Task ImportRowsAsync(
        UserImportBatch request,
        ImportBatchResult result,
        CancellationToken cancellationToken)
    {
        var emails = request.Rows.Select(row => row.Email.Trim()).Distinct().ToArray();
        var usernames = request.Rows.Select(row => row.Username.Trim()).Distinct().ToArray();
        var existingUsers = await uow.Users.Query()
            .IgnoreQueryFilters()
            .Include(user => user.UserRoles)
            .ThenInclude(userRole => userRole.Role)
            .Where(user => emails.Contains(user.Email) || usernames.Contains(user.Username))
            .ToListAsync(cancellationToken);
        var usersByEmail = existingUsers.ToDictionary(user => user.Email, StringComparer.Ordinal);
        var usersByUsername = existingUsers.ToDictionary(user => user.Username, StringComparer.Ordinal);

        var requestedRoleCodes = request.Rows
            .SelectMany(row => row.RoleCodes)
            .Select(value => value.Trim())
            .Where(value => value.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var normalizedRoleCodes = requestedRoleCodes.Select(value => value.ToLower()).ToArray();
        var importedRoles = normalizedRoleCodes.Length == 0
            ? []
            : await uow.Roles.Query()
                .Where(role => normalizedRoleCodes.Contains(role.Code.ToLower()))
                .ToListAsync(cancellationToken);
        var rolesByCode = importedRoles.ToDictionary(role => role.Code, StringComparer.OrdinalIgnoreCase);
        var newUsers = new List<UserEntity>();

        // The batch comes from Jobs, so the rights are those of the person who started the import.
        var requesterHasFullAccess = await uow.RolePermissions.HasFullAccessAsync(
            request.Context.RequestedBy, cancellationToken);
        var requesterMayAssignRoles = requesterHasFullAccess || PermissionChecker.HasPermission(
            $"roles:{(await uow.RolePermissions.GetPermissionMaskByUserIdAsync(
                request.Context.RequestedBy, cancellationToken)).GetValueOrDefault("roles")}", "roles", 4);

        var rolesBeyondRequester = await uow.RolePermissions.GetRolesBeyondAsync(
            request.Context.RequestedBy,
            importedRoles.Select(role => role.Id)
                .Union(existingUsers.SelectMany(user => user.UserRoles).Select(userRole => userRole.RoleId)).ToArray(),
            cancellationToken);

        foreach (var row in request.Rows)
        {
            result.Processed++;
            var email = row.Email.Trim();
            var username = row.Username.Trim();
            var displayName = row.DisplayName.Trim();
            if (ImportBatchProtocol.ValidateRequired(result, row.RowNumber, "email", email, 50) ||
                ImportBatchProtocol.ValidateRequired(result, row.RowNumber, "username", username, 30) ||
                ImportBatchProtocol.ValidateRequired(result, row.RowNumber, "display_name", displayName, 150))
                continue;

            usersByEmail.TryGetValue(email, out var emailOwner);
            usersByUsername.TryGetValue(username, out var usernameOwner);
            if (emailOwner != null && usernameOwner != null && !ReferenceEquals(emailOwner, usernameOwner))
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, "user_identity_conflict", "email",
                    "Email and username belong to different users.");
                continue;
            }

            var user = emailOwner ?? usernameOwner;
            if (user?.DeletedAt != null)
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, "user_deleted", "email",
                    "A deleted user already uses this email or username.");
                continue;
            }
            if (user == null && string.IsNullOrWhiteSpace(row.Password))
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, "password_required", "password",
                    "Password is required when creating a user.");
                continue;
            }

            var roleCodes = row.RoleCodes
                .Select(value => value.Trim())
                .Where(value => value.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var missingRole = roleCodes.FirstOrDefault(code => !rolesByCode.ContainsKey(code));
            if (missingRole != null)
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, "role_not_found", "role_codes",
                    $"Role '{missingRole}' was not found.");
                continue;
            }

            var addedRoles = roleCodes
                .Select(code => rolesByCode[code])
                .Where(role => user == null || user.UserRoles.All(userRole => userRole.RoleId != role.Id))
                .ToArray();
            if (addedRoles.Length > 0 && !requesterMayAssignRoles)
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, "role_assignment_forbidden", "role_codes",
                    "Giving roles needs the permission to update roles.");
                continue;
            }
            if (!requesterHasFullAccess &&
                (addedRoles.Any(role => role.GrantAllPermissions) || user != null && HasFullAccessRole(user)))
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, AccessGuard.FullAccessRequiredCode, "role_codes",
                    "Only a person with full access can change accounts and roles that have full access.");
                continue;
            }
            if (addedRoles.FirstOrDefault(role => rolesBeyondRequester.Contains(role.Id)) is { } strongerRole)
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, AccessGuard.NotHeldCode, "role_codes",
                    $"Role '{strongerRole.Code}' gives permissions that the person who started the import does not have.");
                continue;
            }
            // A new address is enough to reset the password and sign in with all rights of the account.
            if (user != null && user.Id != request.Context.RequestedBy && user.Email != email &&
                user.UserRoles.Any(userRole => userRole.Role.DeletedAt == null && rolesBeyondRequester.Contains(userRole.RoleId)))
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, AccessGuard.StrongerAccountCode, "email",
                    "Only a person who has every permission of this account can change its e-mail address.");
                continue;
            }

            var now = DateTime.UtcNow;
            if (user == null)
            {
                user = new UserEntity
                {
                    Email = email,
                    Username = username,
                    DisplayName = displayName,
                    PasswordHash = PasswordHasher.Hash(row.Password),
                    Bio = string.IsNullOrWhiteSpace(row.Bio) ? null : row.Bio.Trim(),
                    IsActive = !row.HasIsActive || row.IsActive,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                AddImportedRoles(user, addedRoles, now);
                newUsers.Add(user);
                usersByEmail.Add(email, user);
                usersByUsername.Add(username, user);
                result.Created++;
                continue;
            }

            if (!string.Equals(user.Email, email, StringComparison.Ordinal))
            {
                usersByEmail.Remove(user.Email);
                user.Email = email;
                usersByEmail[email] = user;
            }
            if (!string.Equals(user.Username, username, StringComparison.Ordinal))
            {
                usersByUsername.Remove(user.Username);
                user.Username = username;
                usersByUsername[username] = user;
            }
            user.DisplayName = displayName;
            if (!string.IsNullOrWhiteSpace(row.Bio))
                user.Bio = row.Bio.Trim();
            if (row.HasIsActive)
                user.IsActive = row.IsActive;
            AddImportedRoles(user, addedRoles, now);
            user.UpdatedAt = now;
            result.Updated++;
        }

        if (newUsers.Count > 0)
            await uow.Users.AddRangeAsync(newUsers, cancellationToken);
    }

    private static void AddImportedRoles(
        UserEntity user,
        IEnumerable<RoleEntity> roles,
        DateTime createdAt)
    {
        foreach (var role in roles)
            user.UserRoles.Add(new UserRoleEntity
            {
                User = user,
                Role = role,
                RoleId = role.Id,
                CreatedAt = createdAt
            });
    }

    private static bool HasFullAccessRole(UserEntity user) =>
        user.UserRoles.Any(userRole => userRole.Role is { GrantAllPermissions: true, DeletedAt: null });

    private static Dictionary<string, object?> BuildCursorQuery(string? before, string? after)
    {
        var cursor = !string.IsNullOrEmpty(after) ? after : before;
        if (string.IsNullOrEmpty(cursor))
            return ElasticsearchQuery.MatchAll();

        var payload = CursorHelper.Decode<CursorPayload>(cursor);
        var createdAt = new DateTime(payload.CreatedAtTicks, DateTimeKind.Utc);
        var isAfter = !string.IsNullOrEmpty(after);
        return ElasticsearchQuery.Should(
            ElasticsearchQuery.Range("createdAt", gt: isAfter ? null : createdAt, lt: isAfter ? createdAt : null),
            ElasticsearchQuery.Filter(
                ElasticsearchQuery.Term("createdAt", createdAt),
                ElasticsearchQuery.Range("id", gt: isAfter ? null : payload.LastId, lt: isAfter ? payload.LastId : null)));
    }

    public async Task<ServiceResult<UpdatedUser>> UpsertRolesAsync(
        UserRoleUpsert request,
        CancellationToken cancellationToken = default)
    {
        var user = await uow.Users
            .Where(x => x.DeletedAt == null)
            .Include(u => u.UserRoles)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
        if (user == null)
            return ServiceResult<UpdatedUser>.Failure(
                ServiceError.NotFound("User not found", "user_not_found"));

        if (request.RoleIds.Any(roleId => roleId <= 0))
            return ServiceResult<UpdatedUser>.Failure(
                ServiceError.Validation("Role IDs must be positive.", "roleIds", "invalid_role_id"));

        var currentRoleIds = user.UserRoles.Select(ur => ur.RoleId).ToHashSet();
        var newRoleIds = request.RoleIds.ToHashSet();
        var existingRoleIds = await uow.Roles.Query().AsNoTracking()
            .Where(role => newRoleIds.Contains(role.Id) && role.DeletedAt == null)
            .Select(role => role.Id)
            .ToListAsync(cancellationToken);
        if (existingRoleIds.Count != newRoleIds.Count)
            return ServiceResult<UpdatedUser>.Failure(
                ServiceError.NotFound("One or more roles were not found", "role_not_found"));

        // Remove roles not in the new list
        var toRemove = user.UserRoles.Where(ur => !newRoleIds.Contains(ur.RoleId)).ToList();
        foreach (var ur in toRemove)
        {
            user.UserRoles.Remove(ur);
        }

        // Add new roles not already assigned
        var toAdd = newRoleIds.Where(id => !currentRoleIds.Contains(id)).ToList();
        foreach (var roleId in toAdd)
        {
            user.UserRoles.Add(new UserRoleEntity
            {
                UserId = request.UserId,
                RoleId = roleId,
                CreatedAt = DateTime.UtcNow
            });
        }

        await uow.SaveChangesAsync(cancellationToken);

        var avatarUrl = await GetAvatarUrlAsync(user, cancellationToken);
        return ServiceResult<UpdatedUser>.Success(ToUpdatedUser(user, avatarUrl));
    }

    private async Task<UserDetail> ToUserDetailAsync(
        UserEntity user,
        CancellationToken cancellationToken,
        string? avatarUrlOverride = null)
    {
        var avatarUrl = await GetAvatarUrlAsync(user, cancellationToken, avatarUrlOverride);
        var response = new UserDetail
        {
            Id = user.Id,
            Email = user.Email,
            Username = user.Username,
            DisplayName = user.DisplayName,
            AvatarUrl = avatarUrl ?? string.Empty,
            Bio = user.Bio ?? string.Empty,
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt.ToString("O"),
            LastLoginAt = user.LastLoginAt?.ToString("O") ?? string.Empty,
            IsEmailConfirmed = user.IsEmailConfirmed
        };
        response.Roles.AddRange(user.UserRoles
            .Where(userRole => userRole.Role != null && userRole.Role.IsActive && userRole.Role.DeletedAt == null)
            .Select(userRole => new UserRoleMessage
            {
                Id = userRole.Role.Id,
                Name = userRole.Role.Name
            }));
        response.InactiveRoles.AddRange(user.UserRoles
            .Where(userRole => userRole.Role is { IsActive: false, DeletedAt: null })
            .Select(userRole => new UserRoleMessage
            {
                Id = userRole.Role.Id,
                Name = userRole.Role.Name
            }));
        return response;
    }

    private static CreatedUser ToCreatedUser(UserEntity user, string? avatarUrl) => new()
    {
        Id = user.Id,
        Email = user.Email,
        Username = user.Username,
        DisplayName = user.DisplayName,
        AvatarUrl = avatarUrl ?? string.Empty,
        Bio = user.Bio ?? string.Empty
    };

    private static UpdatedUser ToUpdatedUser(UserEntity user, string? avatarUrl) => new()
    {
        Id = user.Id,
        Email = user.Email,
        Username = user.Username,
        DisplayName = user.DisplayName,
        AvatarUrl = avatarUrl ?? string.Empty,
        Bio = user.Bio ?? string.Empty,
        IsActive = user.IsActive
    };

    private static UserProfileMessage ToUserProfileMessage(UserEntity user, string? avatarUrl)
    {
        var response = new UserProfileMessage
        {
            Id = user.Id,
            Email = user.Email,
            Username = user.Username,
            DisplayName = user.DisplayName,
            AvatarUrl = avatarUrl ?? string.Empty,
            Bio = user.Bio ?? string.Empty,
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt.ToString("O")
        };
        response.Roles.AddRange(user.UserRoles
            .Where(userRole => userRole.Role != null)
            .Select(userRole => new UserRoleMessage
            {
                Id = userRole.Role.Id,
                Name = userRole.Role.Name
            }));
        return response;
    }

    private async Task<List<PublicUserProfileMessage>> ToPublicMessagesAsync(
        IReadOnlyCollection<UserEntity> users,
        CancellationToken cancellationToken)
    {
        if (users.Count == 0) return [];
        var ids = users.Select(user => user.Id).ToArray();
        var followerCounts = await uow.UserFollows.Query().AsNoTracking()
            .Where(item => ids.Contains(item.FollowingId))
            .GroupBy(item => item.FollowingId)
            .Select(group => new { UserId = group.Key, Count = group.LongCount() })
            .ToDictionaryAsync(item => item.UserId, item => item.Count, cancellationToken);
        var followingCounts = await uow.UserFollows.Query().AsNoTracking()
            .Where(item => ids.Contains(item.FollowerId))
            .GroupBy(item => item.FollowerId)
            .Select(group => new { UserId = group.Key, Count = group.LongCount() })
            .ToDictionaryAsync(item => item.UserId, item => item.Count, cancellationToken);

        var avatars = await GetAvatarUrlsAsync(users, cancellationToken);
        return users.Select(user => new PublicUserProfileMessage
        {
            Id = user.Id,
            Username = user.Username,
            DisplayName = user.DisplayName,
            AvatarUrl = user.AvatarMediaId.HasValue
                ? avatars.GetValueOrDefault(user.AvatarMediaId.Value) ?? string.Empty
                : string.Empty,
            Bio = user.Bio ?? string.Empty,
            CreatedAt = user.CreatedAt.ToString("O"),
            FollowerCount = followerCounts.GetValueOrDefault(user.Id),
            FollowingCount = followingCounts.GetValueOrDefault(user.Id)
        }).ToList();
    }

    private async Task<Dictionary<long, string>> GetAvatarUrlsAsync(
        IReadOnlyCollection<UserEntity> users, CancellationToken cancellationToken)
    {
        var fileIds = users.Where(user => user.AvatarMediaId.HasValue)
            .Select(user => user.AvatarMediaId!.Value).Distinct().ToArray();
        if (fileIds.Length == 0) return [];
        var files = await mediaClient.GetFilesAsync(fileIds, cancellationToken);
        return files.ToDictionary(file => file.FileId, file => file.Url);
    }

    private async Task<string?> GetAvatarUrlAsync(
        UserEntity user,
        CancellationToken cancellationToken,
        string? avatarUrlOverride = null)
    {
        if (avatarUrlOverride != null || !user.AvatarMediaId.HasValue)
            return avatarUrlOverride;

        return (await mediaClient.GetFileAsync(user.AvatarMediaId.Value, cancellationToken))?.Url;
    }

    private static bool TryDecodeCursor(string cursor, out CursorPayload? payload)
    {
        try
        {
            payload = CursorHelper.Decode<CursorPayload>(cursor);
            return true;
        }
        catch (Exception)
        {
            payload = null;
            return false;
        }
    }
}
