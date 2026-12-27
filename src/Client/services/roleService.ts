import type {
    CreateRoleRequest,
    DeleteManyResponse,
    ListRolesRequest,
    ListRolesResponse,
    RoleProfileMessage,
    UpdateRoleRequest,
} from "@/libs/api";
import { ACCESS_TOKEN_KEY, privateApi, usePrivateApi } from "@/libs/api";
import type { SWRConfiguration } from "swr";
import useSWRMutation from "swr/mutation";

// ---------------------------------------------------------------------------
// Keys
// ---------------------------------------------------------------------------
export const ROLES_PATH = "/api/roles";

function buildListKey(params?: ListRolesRequest) {
    const searchParams = new URLSearchParams();
    if (params?.before) searchParams.set("before", params.before);
    if (params?.after) searchParams.set("after", params.after);
    if (params?.limit) searchParams.set("limit", String(params.limit));
    if (params?.search) searchParams.set("search", params.search);
    if (params?.isSystem !== undefined)
        searchParams.set("isSystem", String(params.isSystem));
    if (params?.isActive !== undefined)
        searchParams.set("isActive", String(params.isActive));
    if (params?.createdAtFrom)
        searchParams.set("createdAtFrom", params.createdAtFrom);
    if (params?.createdAtTo)
        searchParams.set("createdAtTo", params.createdAtTo);

    const queryString = searchParams.toString();
    return queryString
        ? `${ROLES_PATH}?${queryString}`
        : `${ROLES_PATH}?limit=20`;
}

// ---------------------------------------------------------------------------
// Hook: list roles with cursor pagination and full filters
// ---------------------------------------------------------------------------
export function useRoles(
    beforeOrParams?: string | ListRolesRequest | null,
    after?: string,
    limit?: number,
    swrConfig?: SWRConfiguration<ListRolesResponse>,
) {
    const params: ListRolesRequest | undefined =
        typeof beforeOrParams === "object" && beforeOrParams !== null
            ? beforeOrParams
            : {
                  before: beforeOrParams ?? undefined,
                  after,
                  limit: limit ?? 20,
              };

    const key = beforeOrParams === null ? null : buildListKey(params);
    return usePrivateApi<ListRolesResponse>(key, swrConfig);
}

// ---------------------------------------------------------------------------
// Hook: create role
// ---------------------------------------------------------------------------
export function useCreateRole() {
    return useSWRMutation<RoleProfileMessage, Error, string, CreateRoleRequest>(
        ROLES_PATH,
        async (url, { arg }) => {
            const res = await privateApi.post<RoleProfileMessage>(
                url,
                arg as unknown as Record<string, unknown>,
            );
            return res.data;
        },
    );
}

// ---------------------------------------------------------------------------
// Hook: update role
// ---------------------------------------------------------------------------
export function useUpdateRole() {
    return useSWRMutation<RoleProfileMessage, Error, string, UpdateRoleRequest>(
        ROLES_PATH,
        async (url, { arg }) => {
            const { id, ...body } = arg;
            const res = await privateApi.put<RoleProfileMessage>(
                url + "/" + id,
                body,
            );
            return res.data;
        },
    );
}

// ---------------------------------------------------------------------------
// Hook: delete single role  (DELETE /api/roles/{id})
// ---------------------------------------------------------------------------
export function useDeleteRole() {
    return useSWRMutation<{ success: boolean }, Error, string, number>(
        ROLES_PATH,
        async (_url, { arg: id }) => {
            const res = await privateApi.delete<{ success: boolean }>(
                ROLES_PATH + "/" + id,
            );
            return res.data;
        },
    );
}

// ---------------------------------------------------------------------------
// Hook: delete many roles (DELETE /api/roles/batch)
// Uses fetch directly to send JSON body with the DELETE request.
// ---------------------------------------------------------------------------
export function useDeleteManyRoles() {
    return useSWRMutation<DeleteManyResponse, Error, string, number[]>(
        ROLES_PATH,
        async (_url, { arg: ids }) => {
            const token =
                typeof window !== "undefined"
                    ? localStorage.getItem(ACCESS_TOKEN_KEY)
                    : null;
            const res = await fetch(ROLES_PATH + "/batch", {
                method: "DELETE",
                headers: {
                    "Content-Type": "application/json",
                    ...(token ? { Authorization: "Bearer " + token } : {}),
                },
                body: JSON.stringify({ ids }),
            });
            if (!res.ok) {
                const err = await res.json().catch(() => null);
                throw new Error(
                    err?.errors?.join("; ") ||
                        "Delete failed (" + res.status + ")",
                );
            }
            const json = await res.json();
            if (json.hasError)
                throw new Error(json.errors?.join("; ") || "Delete failed");
            return json.data as DeleteManyResponse;
        },
    );
}
