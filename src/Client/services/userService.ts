import {
    cursorQuery,
    useCursorFeed,
    type CursorRequest,
} from "@/hooks/useCursorFeed";
import type {
    CreateUserRequest,
    CurrentUserProfile,
    ListPublicUsersResponse,
    ListUsersRequest,
    ListUsersResponse,
    PublicUserProfileMessage,
    UpdateCurrentUserRequest,
    UpdateUserRequest,
    UpdateUserResponse,
    UserProfileMessage,
} from "@/libs/api";
import { privateApi, publicApi, usePrivateApi, usePublicApi } from "@/libs/api";
import { normalizeApiData } from "@/libs/api/normalize";
import { createPublicBatch } from "@/libs/publicBatch";
import type { SWRConfiguration } from "swr";
import useSWR from "swr";
import useSWRInfinite from "swr/infinite";
import useSWRMutation from "swr/mutation";

export const USERS_PATH = "/api/auth/users";
export const CURRENT_USER_PATH = "/api/auth/me";
export const AUTHORS_PATH = "/api/authors";

interface PublicAuthorsRequest extends CursorRequest {
    search?: string;
    ids?: number[];
}

function buildListUsersKey(params?: ListUsersRequest) {
    const searchParams = new URLSearchParams();
    if (params?.before) searchParams.set("before", params.before);
    if (params?.after) searchParams.set("after", params.after);
    if (params?.limit) searchParams.set("limit", String(params.limit));
    if (params?.search) searchParams.set("search", params.search);
    if (params?.isActive !== undefined)
        searchParams.set("isActive", String(params.isActive));
    if (params?.roleIds && params.roleIds.length > 0)
        searchParams.set("roleIds", params.roleIds.join(","));
    if (params?.createdAtFrom)
        searchParams.set("createdAtFrom", params.createdAtFrom);
    if (params?.createdAtTo)
        searchParams.set("createdAtTo", params.createdAtTo);

    const queryString = searchParams.toString();
    return queryString
        ? `${USERS_PATH}?${queryString}`
        : `${USERS_PATH}?limit=20`;
}

// List users with cursor pagination and full filters
export function useListUsers(
    afterOrParams?: string | ListUsersRequest,
    before?: string,
    limit: number = 20,
    enabled: boolean = true,
    swrConfig?: SWRConfiguration<ListUsersResponse>,
) {
    const isObject =
        typeof afterOrParams === "object" && afterOrParams !== null;
    const isEnabled = isObject
        ? before !== undefined
            ? Boolean(before)
            : true
        : enabled;
    const params: ListUsersRequest | undefined = isObject
        ? afterOrParams
        : {
              after: afterOrParams,
              before,
              limit,
          };

    const key = isEnabled ? buildListUsersKey(params) : null;
    return usePrivateApi<ListUsersResponse>(key, swrConfig);
}

export function useUser(id: number | undefined) {
    return usePrivateApi<UserProfileMessage>(id ? USERS_PATH + "/" + id : null);
}

export function usePublicAuthors(
    params?: PublicAuthorsRequest,
    swrConfig?: SWRConfiguration<ListPublicUsersResponse>,
    enabled = true,
) {
    const searchParams = cursorQuery(params);
    const query = searchParams.toString();
    return usePublicApi<ListPublicUsersResponse>(
        !enabled ? null : query ? `${AUTHORS_PATH}?${query}` : AUTHORS_PATH,
        swrConfig,
    );
}

export function usePublicAuthor(identifier?: string | number | null) {
    return usePublicApi<PublicUserProfileMessage>(
        identifier
            ? `${AUTHORS_PATH}/${encodeURIComponent(String(identifier))}`
            : null,
    );
}

const getAuthorProfiles = createPublicBatch<PublicUserProfileMessage>(async ids => {
    const query = cursorQuery({ ids, limit: 100 });
    const response = await publicApi.get<ListPublicUsersResponse>(`${AUTHORS_PATH}?${query}`);
    const users = normalizeApiData(response.data.users ?? []);
    return Object.fromEntries(users.map(user => [user.id, user]));
});

export function usePublicAuthorProfiles(userIds: readonly number[]) {
    const ids = [...new Set(userIds.filter((id) => id > 0))].sort(
        (left, right) => left - right,
    );
    return useSWR<PublicUserProfileMessage[]>(
        ids.length ? ["public-author-profiles", ids.join(",")] : null,
        async () => Object.values(await getAuthorProfiles(ids)),
        { revalidateOnFocus: false, keepPreviousData: true, shouldRetryOnError: false },
    );
}

// Keep the order supplied by the post overview, even when Auth returns profiles in a different order.
export function useAuthorDirectory(authorIds: readonly number[]) {
    const batchSize = 100;
    const { data, size, setSize, error, mutate, isValidating } = useSWRInfinite(
        (index) => {
            const ids = authorIds.slice(index * batchSize, (index + 1) * batchSize);
            return ids.length ? ["author-directory", ids] as const : null;
        },
        async ([, ids]: readonly [string, number[]]) => {
            const profiles = await getAuthorProfiles(ids);
            return ids.flatMap(id => profiles[id] ? [profiles[id]] : []);
        },
        { revalidateFirstPage: false, revalidateOnFocus: false, shouldRetryOnError: false },
    );
    return {
        authors: data?.flat() ?? [],
        hasMore: (data?.length ?? 0) * batchSize < authorIds.length,
        loading: authorIds.length > 0 && !error && (!data || isValidating || size > data.length),
        error,
        retry: () => void mutate().catch(() => undefined),
        loadMore: () => void setSize(current => current + 1).catch(() => undefined),
    };
}

export function useCurrentUser(enabled = true) {
    return usePrivateApi<CurrentUserProfile>(
        enabled ? CURRENT_USER_PATH : null,
        {
            shouldRetryOnError: false,
        },
    );
}

export function useUpdateCurrentUser() {
    return useSWRMutation<
        UpdateUserResponse,
        Error,
        string,
        UpdateCurrentUserRequest
    >(CURRENT_USER_PATH, async (url, { arg }) => {
        const response = await privateApi.put<UpdateUserResponse>(
            url,
            arg as unknown as Record<string, unknown>,
        );
        return response.data;
    });
}

export function useFollowingUserIds(enabled = true) {
    return usePrivateApi<{ userIds: number[] }>(
        enabled ? `${AUTHORS_PATH}/following/ids` : null,
    );
}

export function useInfinitePublicAuthors(
    params?: PublicAuthorsRequest,
    enabled = true,
) {
    return useCursorFeed<ListPublicUsersResponse, PublicUserProfileMessage>(
        AUTHORS_PATH,
        params,
        "users",
        enabled,
    );
}

export function useFollowingUsers(params?: CursorRequest, enabled = true) {
    return useCursorFeed<ListPublicUsersResponse, PublicUserProfileMessage>(
        `${AUTHORS_PATH}/following`,
        params,
        "users",
        enabled,
        true,
    );
}

export function useFollowUser() {
    return useSWRMutation<{ success: boolean }, Error, string, number>(
        `${AUTHORS_PATH}/follow`,
        async (_url, { arg: userId }) => {
            const response = await privateApi.post<{ success: boolean }>(
                `${AUTHORS_PATH}/${userId}/follow`,
            );
            return response.data;
        },
    );
}

export function useUnfollowUser() {
    return useSWRMutation<{ success: boolean }, Error, string, number>(
        `${AUTHORS_PATH}/follow`,
        async (_url, { arg: userId }) => {
            const response = await privateApi.delete<{ success: boolean }>(
                `${AUTHORS_PATH}/${userId}/follow`,
            );
            return response.data;
        },
    );
}

export function useCreateUser() {
    return useSWRMutation<UserProfileMessage, Error, string, CreateUserRequest>(
        USERS_PATH,
        async (url, { arg }) => {
            const res = await privateApi.post<UserProfileMessage>(
                url,
                arg as unknown as Record<string, unknown>,
            );
            return res.data;
        },
    );
}

export function useUpdateUser() {
    return useSWRMutation<UserProfileMessage, Error, string, UpdateUserRequest>(
        USERS_PATH,
        async (url, { arg }) => {
            const { id, ...body } = arg;
            const res = await privateApi.put<UserProfileMessage>(
                url + "/" + id,
                body,
            );
            return res.data;
        },
    );
}

export function useDeleteUser() {
    return useSWRMutation<{ success: boolean }, Error, string, number>(
        USERS_PATH,
        async (_url, { arg: id }) => {
            const res = await privateApi.delete<{ success: boolean }>(
                USERS_PATH + "/" + id,
            );
            return res.data;
        },
    );
}

export function useDeleteManyUsers() {
    return useSWRMutation<{ deletedCount: number }, Error, string, number[]>(
        USERS_PATH,
        async (_url, { arg: ids }) => {
            const numericIds = ids.map(Number);
            const token =
                typeof window !== "undefined"
                    ? localStorage.getItem("access_token")
                    : null;
            const res = await fetch(USERS_PATH + "/batch", {
                method: "DELETE",
                headers: {
                    "Content-Type": "application/json",
                    ...(token ? { Authorization: "Bearer " + token } : {}),
                },
                body: JSON.stringify({ ids: numericIds }),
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
            return json.data as { deletedCount: number };
        },
    );
}
