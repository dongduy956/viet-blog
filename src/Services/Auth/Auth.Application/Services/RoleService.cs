using Auth.Application.Interfaces;
using Auth.Domain.Entities;
using Auth.Domain.Interfaces;
using Auth.Infrastructure.Sinks;
using Contracts.Common;
using Contracts.Protos.Auth;
using Contracts.Protos.Imports;
using Contracts.Results;
using Elasticsearch;
using Microsoft.EntityFrameworkCore;

namespace Auth.Application.Services;

public class RoleService(IAuthUnitOfWork uow, IRoleSearchService roleSearchService) : IRoleService
{
    internal static ServiceError SystemRoleReadOnly { get; } =
        ServiceError.Forbidden("Built-in roles cannot be changed", "system_role_read_only");

    public async Task<ServiceResult<RoleDetail>> GetByIdAsync(
        RoleLookup request,
        CancellationToken cancellationToken = default)
    {
        var role = await uow.Roles.Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == request.Id && r.DeletedAt == null, cancellationToken);
        return role == null
            ? ServiceResult<RoleDetail>.Failure(ServiceError.NotFound("Role not found", "role_not_found"))
            : ServiceResult<RoleDetail>.Success(new RoleDetail { Role = ToMessage(role) });
    }

    public async Task<ServiceResult<RoleDetail>> CreateAsync(
        RoleCreation request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Code))
            return ServiceResult<RoleDetail>.Failure(ServiceError.Validation("Role code is required", "code"));
        if (string.IsNullOrWhiteSpace(request.Name))
            return ServiceResult<RoleDetail>.Failure(ServiceError.Validation("Role name is required", "name"));
        if (await uow.Roles.IsCodeTakenAsync(request.Code, cancellationToken))
            return ServiceResult<RoleDetail>.Failure(
                ServiceError.Conflict("Role code already taken", "role_code_taken", "code"));
        if (await uow.Roles.IsNameTakenAsync(request.Name, cancellationToken: cancellationToken))
            return ServiceResult<RoleDetail>.Failure(
                ServiceError.Conflict("Role name already taken", "role_name_taken", "name"));

        var role = new RoleEntity
        {
            Code = request.Code,
            Name = request.Name,
            Description = string.IsNullOrEmpty(request.Description) ? null : request.Description,
            IsActive = true,
            GrantAllPermissions = false,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        role = await uow.Roles.AddAsync(role, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<RoleDetail>.Success(new RoleDetail { Role = ToMessage(role) });
    }

    public async Task<ServiceResult<RoleDetail>> UpdateAsync(
        RoleUpdate request,
        CancellationToken cancellationToken = default)
    {
        var role = await uow.Roles
                            .Where(x => x.Id == request.Id && x.DeletedAt == null)
                            .FirstOrDefaultAsync(cancellationToken);
        if (role == null)
            return ServiceResult<RoleDetail>.Failure(ServiceError.NotFound("Role not found", "role_not_found"));
        if (role.IsSystem)
            return ServiceResult<RoleDetail>.Failure(SystemRoleReadOnly);

        var code = string.IsNullOrWhiteSpace(request.Code) ? null : request.Code;
        var name = string.IsNullOrWhiteSpace(request.Name) ? null : request.Name;
        var description = string.IsNullOrEmpty(request.Description) ? null : request.Description;
        if (code != null && code != role.Code)
        {
            if (await uow.Roles.IsCodeTakenAsync(code, cancellationToken))
                return ServiceResult<RoleDetail>.Failure(
                    ServiceError.Conflict("Role code already taken", "role_code_taken", "code"));
            role.Code = code;
        }
        if (name != null && name != role.Name)
        {
            if (await uow.Roles.IsNameTakenAsync(name, role.Id, cancellationToken))
                return ServiceResult<RoleDetail>.Failure(
                    ServiceError.Conflict("Role name already taken", "role_name_taken", "name"));
            role.Name = name;
        }
        if (description != null) role.Description = description;
        role.IsActive = request.IsActive;

        role.UpdatedAt = DateTime.UtcNow;
        await uow.Roles.UpdateAsync(role, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<RoleDetail>.Success(new RoleDetail { Role = ToMessage(role) });
    }

    public async Task<ServiceResult<DeleteRoleResult>> DeleteAsync(
        RoleLookup request,
        CancellationToken cancellationToken = default)
    {
        var role = await uow.Roles
                            .Where(x => x.Id == request.Id && x.DeletedAt == null)
                            .FirstOrDefaultAsync(cancellationToken);
        if (role == null)
            return ServiceResult<DeleteRoleResult>.Failure(ServiceError.NotFound("Role not found", "role_not_found"));
        if (role.IsSystem)
            return ServiceResult<DeleteRoleResult>.Failure(SystemRoleReadOnly);
        role.DeletedAt = DateTime.UtcNow;
        role.UpdatedAt = DateTime.UtcNow;
        await uow.Roles.UpdateAsync(role, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<DeleteRoleResult>.Success(new DeleteRoleResult { Success = true });
    }

    public async Task<ServiceResult<BatchDeletionResult>> DeleteManyAsync(
        BatchDeletion request,
        CancellationToken cancellationToken = default)
    {
        var roles = await uow.Roles.Query()
            .Where(r => request.Ids.Contains(r.Id) && r.DeletedAt == null)
            .ToListAsync(cancellationToken);
        if (roles.Any(role => role.IsSystem))
            return ServiceResult<BatchDeletionResult>.Failure(SystemRoleReadOnly);

        foreach (var role in roles)
        {
            role.DeletedAt = DateTime.UtcNow;
            role.UpdatedAt = DateTime.UtcNow;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<BatchDeletionResult>.Success(new BatchDeletionResult { DeletedCount = roles.Count });
    }

    public async Task<ServiceResult<RoleCatalog>> ListAsync(
        RoleParams request,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(request.After) && !string.IsNullOrEmpty(request.Before))
            return ServiceResult<RoleCatalog>.Failure(
                ServiceError.Validation("Use either before or after, not both.", "before", "invalid_cursor"));
        var cursor = !string.IsNullOrEmpty(request.After) ? request.After : request.Before;
        if (!string.IsNullOrEmpty(cursor) && !TryDecodeCursor(cursor))
            return ServiceResult<RoleCatalog>.Failure(
                ServiceError.Validation("Invalid pagination cursor.", "before", "invalid_cursor"));

        request = request.Clone();
        request.Limit = Math.Clamp(request.Limit > 0 ? request.Limit : 20, 1, 100);

        var hasAfter = !string.IsNullOrEmpty(request.After);
        var hasBefore = !string.IsNullOrEmpty(request.Before);
        var fetchedRecords = HasFilters(request)
            ? await SearchRolesAsync(request, cancellationToken)
            : await ListRolesFromDatabaseAsync(request, cancellationToken);

        string EncodeRoleCursor(RoleEntity role) => CursorHelper.Encode(new CursorPayload
        {
            CreatedAtTicks = role.CreatedAt.Ticks,
            LastId = role.Id
        });

        var result = CursorPagination.ProcessPage(fetchedRecords, request.Limit, hasAfter, hasBefore, EncodeRoleCursor);

        var response = new RoleCatalog
        {
            Before = result.BeforeCursor ?? string.Empty,
            After = result.AfterCursor ?? string.Empty
        };
        response.Roles.AddRange(result.Items.Select(ToMessage));
        return ServiceResult<RoleCatalog>.Success(response);
    }

    public Task<ImportBatchResult> ImportAsync(
        RoleImportBatch request,
        CancellationToken cancellationToken = default) =>
        ImportBatchProtocol.ExecuteAsync(
            request,
            request.Context,
            "roles",
            request.Rows.Count,
            uow,
            uow.ImportBatchReceipts,
            (result, token) => ImportRowsAsync(request, result, token),
            cancellationToken);

    private async Task ImportRowsAsync(
        RoleImportBatch request,
        ImportBatchResult result,
        CancellationToken cancellationToken)
    {
        var codes = request.Rows.Select(row => row.Code.Trim()).Distinct().ToArray();
        var names = request.Rows.Select(row => row.Name.Trim()).Distinct().ToArray();
        var existingRoles = await uow.Roles.Query()
            .IgnoreQueryFilters()
            .Where(role => codes.Contains(role.Code) || names.Contains(role.Name))
            .ToListAsync(cancellationToken);
        var rolesByCode = existingRoles.ToDictionary(role => role.Code, StringComparer.Ordinal);
        var rolesByName = existingRoles.ToDictionary(role => role.Name, StringComparer.Ordinal);
        var requesterHasFullAccess = await uow.RolePermissions.HasFullAccessAsync(
            request.Context.RequestedBy, cancellationToken);
        var rolesBeyondRequester = await uow.RolePermissions.GetRolesBeyondAsync(
            request.Context.RequestedBy, existingRoles.Select(role => role.Id).ToArray(), cancellationToken);
        var newRoles = new List<RoleEntity>();

        foreach (var row in request.Rows)
        {
            result.Processed++;
            var code = row.Code.Trim();
            var name = row.Name.Trim();
            if (ImportBatchProtocol.ValidateRequired(result, row.RowNumber, "code", code, 100) ||
                ImportBatchProtocol.ValidateRequired(result, row.RowNumber, "name", name, 150))
                continue;

            rolesByCode.TryGetValue(code, out var role);
            if (role?.DeletedAt != null)
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, "role_deleted", "code",
                    "A deleted role already uses this code and cannot be restored by import.");
                continue;
            }
            if (role?.IsSystem == true)
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, "system_role_read_only", "code",
                    "System roles cannot be changed by import.");
                continue;
            }
            if (role?.GrantAllPermissions == true && !requesterHasFullAccess)
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, AccessGuard.FullAccessRequiredCode, "code",
                    "Only a person with full access can change a role that has full access.");
                continue;
            }
            if (role is { IsActive: false } && row.HasIsActive && row.IsActive && rolesBeyondRequester.Contains(role.Id))
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, AccessGuard.NotHeldCode, "is_active",
                    "Switching on a role needs every permission that it gives.");
                continue;
            }
            if (rolesByName.TryGetValue(name, out var nameOwner) && !ReferenceEquals(nameOwner, role))
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, "role_name_taken", "name",
                    "Role name already taken.");
                continue;
            }

            var now = DateTime.UtcNow;
            if (role == null)
            {
                role = new RoleEntity
                {
                    Code = code,
                    Name = name,
                    Description = string.IsNullOrWhiteSpace(row.Description) ? null : row.Description.Trim(),
                    IsActive = !row.HasIsActive || row.IsActive,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                newRoles.Add(role);
                rolesByCode.Add(code, role);
                rolesByName.Add(name, role);
                result.Created++;
                continue;
            }

            if (!string.Equals(role.Name, name, StringComparison.Ordinal))
            {
                rolesByName.Remove(role.Name);
                role.Name = name;
                rolesByName[name] = role;
            }
            if (!string.IsNullOrWhiteSpace(row.Description))
                role.Description = row.Description.Trim();
            if (row.HasIsActive)
                role.IsActive = row.IsActive;
            role.UpdatedAt = now;
            result.Updated++;
        }

        if (newRoles.Count > 0)
            await uow.Roles.AddRangeAsync(newRoles, cancellationToken);
    }

    private static RoleProfileMessage ToMessage(RoleEntity role) => new()
    {
        Id = role.Id,
        Code = role.Code,
        Name = role.Name,
        Description = role.Description ?? string.Empty,
        IsSystem = role.IsSystem,
        IsActive = role.IsActive,
        CreatedAt = role.CreatedAt.ToString("O")
    };

    private async Task<List<RoleEntity>> SearchRolesAsync(
        RoleParams request,
        CancellationToken cancellationToken)
    {
        var searchResult = await roleSearchService.SearchAsync(
            new
            {
                size = request.Limit + 1,
                sort = new object[]
                {
                    new { createdAt = "desc" },
                    new { id = "desc" }
                },
                query = BuildQuery(request)
            },
            cancellationToken: cancellationToken);
        var ids = searchResult.Ids.ToList();
        var rolesById = await uow.Roles.Query()
            .AsNoTracking()
            .Where(role => ids.Contains(role.Id) && role.DeletedAt == null)
            .ToDictionaryAsync(role => role.Id, cancellationToken);

        return ids
            .Where(rolesById.ContainsKey)
            .Select(id => rolesById[id])
            .ToList();
    }

    private async Task<List<RoleEntity>> ListRolesFromDatabaseAsync(
        RoleParams request,
        CancellationToken cancellationToken)
    {
        var query = uow.Roles.Query()
            .AsNoTracking()
            .Where(role => role.DeletedAt == null);
        var cursor = !string.IsNullOrEmpty(request.After) ? request.After : request.Before;

        if (!string.IsNullOrEmpty(cursor))
        {
            var payload = CursorHelper.Decode<CursorPayload>(cursor);
            var createdAt = new DateTime(payload.CreatedAtTicks, DateTimeKind.Utc);

            query = !string.IsNullOrEmpty(request.After)
                ? query.Where(role =>
                    role.CreatedAt < createdAt ||
                    role.CreatedAt == createdAt && role.Id < payload.LastId)
                : query.Where(role =>
                    role.CreatedAt > createdAt ||
                    role.CreatedAt == createdAt && role.Id > payload.LastId);
        }

        return await query
            .OrderByDescending(role => role.CreatedAt)
            .ThenByDescending(role => role.Id)
            .Take(request.Limit + 1)
            .ToListAsync(cancellationToken);
    }

    private static bool HasFilters(RoleParams request) =>
        !string.IsNullOrWhiteSpace(request.Search) ||
        request.HasIsSystem ||
        request.HasIsActive ||
        request.CreatedAtFrom != null ||
        request.CreatedAtTo != null;

    private static Dictionary<string, object?> BuildQuery(RoleParams request)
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
                ["code", "name", "description"],
                type: "bool_prefix"));
        }

        if (request.HasIsSystem)
            filter.Add(ElasticsearchQuery.Term("isSystem", request.IsSystem));
        if (request.HasIsActive)
            filter.Add(ElasticsearchQuery.Term("isActive", request.IsActive));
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

    private static bool TryDecodeCursor(string cursor)
    {
        try
        {
            CursorHelper.Decode<CursorPayload>(cursor);
            return true;
        }
        catch
        {
            return false;
        }
    }
}

