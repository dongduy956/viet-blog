import type { SWRConfiguration } from "swr";
import useSWRMutation from "swr/mutation";
import { privateApi, usePrivateApi, usePublicApi } from "@/libs/api";
import type {
    CategoryProfileMessage,
    CreateCategoryRequest,
    UpdateCategoryRequest,
    ListCategoriesResponse,
} from "@/libs/api";

export const CATEGORIES_PATH = "/api/posts/categories";

function listKey(before?: string, after?: string, limit: number = 20) {
    const params = new URLSearchParams();
    if (before) params.set("before", before);
    if (after) params.set("after", after);
    params.set("limit", String(limit));
    return CATEGORIES_PATH + "?" + params.toString();
}

/** Hook: Public lấy danh sách chuyên mục cho độc giả */
export function usePublicCategories(
    limit = 50,
    swrConfig?: SWRConfiguration<ListCategoriesResponse>,
) {
    return usePublicApi<ListCategoriesResponse>(
        `${CATEGORIES_PATH}?limit=${limit}`,
        swrConfig,
    );
}

export function useCategories(
    before?: string,
    after?: string,
    limit?: number,
    swrConfig?: SWRConfiguration<ListCategoriesResponse>,
    enabled: boolean = true,
) {
    const key = !enabled
        ? null
        : before || after || limit != null
          ? listKey(before, after, limit)
          : CATEGORIES_PATH + "?limit=20";
    return usePrivateApi<ListCategoriesResponse>(key, swrConfig);
}

export function useCreateCategory() {
    return useSWRMutation<
        CategoryProfileMessage,
        Error,
        string,
        CreateCategoryRequest
    >(CATEGORIES_PATH, async (url, { arg }) => {
        const res = await privateApi.post<CategoryProfileMessage>(
            url,
            arg as unknown as Record<string, unknown>,
        );
        return res.data;
    });
}

export function useUpdateCategory() {
    return useSWRMutation<
        CategoryProfileMessage,
        Error,
        string,
        UpdateCategoryRequest
    >(CATEGORIES_PATH, async (url, { arg }) => {
        const { id, ...body } = arg;
        const res = await privateApi.put<CategoryProfileMessage>(
            url + "/" + id,
            body,
        );
        return res.data;
    });
}

export function useDeleteCategory() {
    return useSWRMutation<{ success: boolean }, Error, string, number>(
        CATEGORIES_PATH,
        async (_url, { arg: id }) => {
            const res = await privateApi.delete<{ success: boolean }>(
                CATEGORIES_PATH + "/" + id,
            );
            return res.data;
        },
    );
}

export function useDeleteManyCategories() {
    return useSWRMutation<{ deletedCount: number }, Error, string, number[]>(
        CATEGORIES_PATH,
        async (url, { arg: ids }) => {
            const response = await privateApi.deleteWithBody<{ deletedCount: number }>(
                url + "/batch", { ids },
            );
            return response.data;
        },
    );
}

