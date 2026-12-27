import useSWRMutation from "swr/mutation";
import { privateApi, usePrivateApi } from "@/libs/api";
import type {
    ModulePermissions,
    RolePermissionUpsert,
    UpsertRolePermissionsResult,
    UpsertUserRolesRequest,
    UpsertUserRolesResponse,
} from "@/libs/api";

export const PERMISSIONS_MODULES_PATH = "/api/auth/permissions/modules";
export const PERMISSIONS_USERS_PATH = "/api/auth/permissions/users";
export const PERMISSIONS_ROLES_PATH = "/api/auth/permissions/roles";
export const USER_ROLES_PATH = "/api/auth/users";

const MODULE_ICONS: Record<string, string> = {
    posts: "📝",
    categories: "📁",
    tags: "🏷️",
    series: "📚",
    media: "🖼️",
    comments: "💬",
    users: "👥",
    roles: "🛡️",
    notifications: "🔔",
    settings: "⚙️",
};

export function getModuleIcon(moduleCode: string) {
    return MODULE_ICONS[moduleCode] ?? "🔐";
}

export function useModulePermissions(roleId?: number) {
    const path = roleId ? `${PERMISSIONS_MODULES_PATH}/${roleId}` : null;
    return usePrivateApi<ModulePermissions>(path);
}

export function useUserPermissions(userId?: number) {
    const path = userId ? `${PERMISSIONS_USERS_PATH}/${userId}` : null;
    return usePrivateApi<ModulePermissions>(path);
}

export function useUpsertRolePermissions() {
    return useSWRMutation<
        UpsertRolePermissionsResult,
        Error,
        string,
        RolePermissionUpsert
    >(PERMISSIONS_ROLES_PATH, async (url, { arg }) => {
        const res = await privateApi.put<UpsertRolePermissionsResult>(
            url,
            arg as unknown as Record<string, unknown>,
        );
        return res.data;
    });
}

export function useUpsertUserRoles() {
    return useSWRMutation<
        UpsertUserRolesResponse,
        Error,
        string,
        UpsertUserRolesRequest
    >(USER_ROLES_PATH, async (url, { arg }) => {
        const res = await privateApi.put<UpsertUserRolesResponse>(
            `${url}/${arg.userId}/roles`,
            { roleIds: arg.roleIds },
        );
        return res.data;
    });
}

