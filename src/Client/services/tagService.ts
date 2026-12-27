import type {
    CreateTagRequest,
    ListTagsResponse,
    TagProfileMessage,
    UpdateTagRequest,
} from "@/libs/api";
import { privateApi, usePrivateApi, usePublicApi } from "@/libs/api";
import type { SWRConfiguration } from "swr";
import useSWRMutation from "swr/mutation";

export const TAGS_PATH = "/api/posts/tags";

export function usePublicTags(
    limit = 50,
    swrConfig?: SWRConfiguration<ListTagsResponse>,
) {
    return usePublicApi<ListTagsResponse>(
        `${TAGS_PATH}?limit=${limit}`,
        swrConfig,
    );
}

function listKey(before?: string, after?: string, limit: number = 20) {
    const params = new URLSearchParams();
    if (before) params.set("before", before);
    if (after) params.set("after", after);
    params.set("limit", String(limit));
    return TAGS_PATH + "?" + params.toString();
}

export function useTags(
    before?: string,
    after?: string,
    limit?: number,
    swrConfig?: SWRConfiguration<ListTagsResponse>,
    enabled: boolean = true,
) {
    const key = !enabled
        ? null
        : before || after || limit != null
          ? listKey(before, after, limit)
          : TAGS_PATH + "?limit=20";
    return usePrivateApi<ListTagsResponse>(key, swrConfig);
}

export function useCreateTag() {
    return useSWRMutation<TagProfileMessage, Error, string, CreateTagRequest>(
        TAGS_PATH,
        async (url, { arg }) => {
            const res = await privateApi.post<TagProfileMessage>(
                url,
                arg as unknown as Record<string, unknown>,
            );
            return res.data;
        },
    );
}

export function useUpdateTag() {
    return useSWRMutation<TagProfileMessage, Error, string, UpdateTagRequest>(
        TAGS_PATH,
        async (url, { arg }) => {
            const { id, ...body } = arg;
            const res = await privateApi.put<TagProfileMessage>(
                url + "/" + id,
                body,
            );
            return res.data;
        },
    );
}

export function useDeleteTag() {
    return useSWRMutation<{ success: boolean }, Error, string, number>(
        TAGS_PATH,
        async (_url, { arg: id }) => {
            const res = await privateApi.delete<{ success: boolean }>(
                TAGS_PATH + "/" + id,
            );
            return res.data;
        },
    );
}

export function useDeleteManyTags() {
    return useSWRMutation<{ deletedCount: number }, Error, string, number[]>(
        TAGS_PATH,
        async (url, { arg: ids }) => {
            const response = await privateApi.deleteWithBody<{ deletedCount: number }>(
                url + "/batch", { ids },
            );
            return response.data;
        },
    );
}
