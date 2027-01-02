import { useCursorFeed, type CursorRequest } from "@/hooks/useCursorFeed";
import { normalizeApiData } from "@/libs/api/normalize";
import type {
    AdminListPostsRequest,
    AdminListPostsResponse,
    CommentDetail,
    CommentDto,
    CommentLikeResult,
    CreateCommentRequest,
    CreateCommentResponse,
    CreatePostRequest,
    ListCommentsResponse,
    ListPostsRequest,
    ListPostsResponse,
    PostDto,
    PostInteractionResponse,
    PostRevision,
    SavedPostIdsResponse,
    UpdatePostRequest,
} from "@/libs/api";
import {
    privateApi,
    publicApi,
    tokenStorage,
    usePrivateApi,
    usePublicApi,
} from "@/libs/api";
import type { SWRConfiguration } from "swr";
import useSWRMutation from "swr/mutation";

export const POSTS_PATH = "/api/posts";
export const ADMIN_POSTS_PATH = "/api/admin/posts";

export function useInfinitePosts(params?: ListPostsRequest, enabled = true) {
    return useCursorFeed<ListPostsResponse, PostDto>(
        POSTS_PATH,
        params,
        "posts",
        enabled,
    );
}

/** Hook: Admin lấy danh sách bài viết kèm bộ lọc đầy đủ */
export function useAdminPosts(
    params?: AdminListPostsRequest,
    swrConfig?: SWRConfiguration<AdminListPostsResponse>,
    enabled = true,
) {
    const searchParams = new URLSearchParams();
    if (params?.limit) searchParams.set("limit", String(params.limit));
    if (params?.before) searchParams.set("before", params.before);
    if (params?.after) searchParams.set("after", params.after);
    if (params?.search) searchParams.set("search", params.search);
    if (params?.isFeatured !== undefined)
        searchParams.set("isFeatured", String(params.isFeatured));
    if (params?.authorIds && params.authorIds.length > 0)
        searchParams.set("authorIds", params.authorIds.join(","));
    if (params?.categoryIds && params.categoryIds.length > 0)
        searchParams.set("categoryIds", params.categoryIds.join(","));
    if (params?.statuses && params.statuses.length > 0)
        searchParams.set("statuses", params.statuses.join(","));
    if (params?.tagIds && params.tagIds.length > 0)
        searchParams.set("tagIds", params.tagIds.join(","));
    if (params?.seriesIds && params.seriesIds.length > 0)
        searchParams.set("seriesIds", params.seriesIds.join(","));
    if (params?.createdAtFrom)
        searchParams.set("createdAtFrom", params.createdAtFrom);
    if (params?.createdAtTo)
        searchParams.set("createdAtTo", params.createdAtTo);
    if (params?.publishedAtFrom)
        searchParams.set("publishedAtFrom", params.publishedAtFrom);
    if (params?.publishedAtTo)
        searchParams.set("publishedAtTo", params.publishedAtTo);

    const queryString = searchParams.toString();
    const key = !enabled
        ? null
        : queryString
          ? `${ADMIN_POSTS_PATH}?${queryString}`
          : `${ADMIN_POSTS_PATH}?limit=20`;

    return usePrivateApi<AdminListPostsResponse>(key, swrConfig);
}

/** Hook: lấy danh sách bài viết public (hỗ trợ lọc theo page, category, status, search) */
export function usePosts(
    params?: ListPostsRequest,
    swrConfig?: SWRConfiguration<ListPostsResponse>,
    enabled = true,
) {
    const searchParams = new URLSearchParams();
    if (params?.before) searchParams.set("before", params.before);
    if (params?.after) searchParams.set("after", params.after);
    if (params?.limit) searchParams.set("limit", String(params.limit));
    if (params?.status) searchParams.set("status", params.status);
    if (params?.categoryId)
        searchParams.set("categoryId", String(params.categoryId));
    if (params?.authorId) searchParams.set("authorId", String(params.authorId));
    if (params?.search) searchParams.set("search", params.search);
    if (params?.tagId) searchParams.set("tagId", String(params.tagId));
    if (params?.categorySlug)
        searchParams.set("categorySlug", params.categorySlug);
    if (params?.tagSlug) searchParams.set("tagSlug", params.tagSlug);
    if (params?.seriesId) searchParams.set("seriesId", String(params.seriesId));
    if (params?.isFeatured !== undefined)
        searchParams.set("isFeatured", String(params.isFeatured));
    if (params?.sortBy) searchParams.set("sortBy", params.sortBy);
    if (params?.minReadingTime)
        searchParams.set("minReadingTime", String(params.minReadingTime));
    if (params?.maxReadingTime)
        searchParams.set("maxReadingTime", String(params.maxReadingTime));
    if (params?.categorySlugs?.length)
        searchParams.set("categorySlugs", params.categorySlugs.join(","));
    if (params?.tagSlugs?.length)
        searchParams.set("tagSlugs", params.tagSlugs.join(","));
    if (params?.publishedSince)
        searchParams.set("publishedSince", params.publishedSince);
    if (params?.readingTimeRanges?.length)
        searchParams.set(
            "readingTimeRanges",
            params.readingTimeRanges.join(","),
        );

    const queryString = searchParams.toString();
    const key = !enabled
        ? null
        : queryString
          ? `${POSTS_PATH}?${queryString}`
          : POSTS_PATH;

    return usePublicApi<ListPostsResponse>(key, swrConfig);
}

/** Hook: lấy chi tiết một bài viết theo ID */
export function usePostById(id?: number | string | null) {
    const key = id ? `${POSTS_PATH}/${id}` : null;
    return usePublicApi<{ post: PostDto }>(key);
}

/** Hook: Admin lấy chi tiết một bài viết theo ID */
export function useAdminPostById(id?: number | string | null) {
    const key = id ? `${ADMIN_POSTS_PATH}/${id}` : null;
    return usePrivateApi<{ post: PostDto }>(key);
}

/** Hook: lấy chi tiết một bài viết theo slug */
export function usePostBySlug(slug?: string | null, fallback?: PostDto | null) {
    const key = slug ? `${POSTS_PATH}/slug/${encodeURIComponent(slug)}` : null;
    const result = usePublicApi<{ post: PostDto }>(key, fallback
        ? { fallbackData: { post: fallback }, revalidateOnMount: false } : undefined);
    return { ...result, post: result.data?.post ?? null };
}

/** Hook: lấy danh sách bình luận của bài viết */
export function usePostComments(
    postId?: number | string | null,
    params?: CursorRequest,
    signedIn = false,
) {
    return useCursorFeed<ListCommentsResponse, CommentDto>(
        `${POSTS_PATH}/comments`,
        { ...params, postId, threaded: true },
        "comments",
        Boolean(postId),
        // Only with a token does the answer say which comments the reader likes.
        signedIn,
    );
}

/** Own comments on this post that still wait for approval. Nobody else sees them. */
export function usePendingComments(postId: number, enabled: boolean) {
    const query = usePrivateApi<ListCommentsResponse>(enabled ? `${POSTS_PATH}/comments/mine?limit=50` : null);
    return {
        ...query,
        pending: (query.data?.comments ?? []).filter(item => item.postId === postId && item.status === "pending"),
    };
}

export async function updateMyComment(id: number, content: string) {
    return (await privateApi.put<CommentDetail>(`${POSTS_PATH}/comments/${id}`, { content })).data;
}

export async function deleteMyComment(id: number) {
    await privateApi.delete(`${POSTS_PATH}/comments/${id}`);
}

export async function likeComment(id: number, like: boolean) {
    const path = `${POSTS_PATH}/comments/${id}/like`;
    return (await (like ? privateApi.post<CommentLikeResult>(path, {}) : privateApi.delete<CommentLikeResult>(path))).data;
}

export async function reportComment(id: number, reason: string) {
    await privateApi.post(`${POSTS_PATH}/comments/${id}/report`, { reason });
}

export function useDeletedPosts(search: string, enabled = true) {
    const query = new URLSearchParams({ limit: "50" });
    if (search) query.set("search", search);
    return usePrivateApi<AdminListPostsResponse>(enabled ? `${ADMIN_POSTS_PATH}/deleted?${query}` : null);
}

export async function restorePost(id: number) {
    return (await privateApi.post<{ post: PostDto }>(`${ADMIN_POSTS_PATH}/${id}/restore`, {})).data.post;
}

export function usePostRevisions(postId: number | string, enabled: boolean) {
    return usePrivateApi<{ revisions?: PostRevision[] }>(enabled ? `${ADMIN_POSTS_PATH}/${postId}/revisions` : null);
}

export async function loadPostRevision(postId: number | string, id: number) {
    const response = await privateApi.get<{ revision: PostRevision }>(`${ADMIN_POSTS_PATH}/${postId}/revisions/${id}`);
    return normalizeApiData(response.data.revision);
}

/** Hook: tạo bình luận mới cho bài viết */
export function useCreateComment() {
    return useSWRMutation<
        CreateCommentResponse,
        Error,
        string,
        CreateCommentRequest
    >(`${POSTS_PATH}/comments`, async (url, { arg }) => {
        const res = await privateApi.post<CreateCommentResponse>(
            url,
            arg as unknown as Record<string, unknown>,
        );
        return res.data;
    });
}

export function useSavedPostIds(enabled = true) {
    return usePrivateApi<SavedPostIdsResponse>(
        enabled ? `${POSTS_PATH}/saved/ids` : null,
    );
}

export function useSavedPosts(
    params?: CursorRequest & { categorySlug?: string },
    enabled = true,
) {
    return useCursorFeed<ListPostsResponse, PostDto>(
        `${POSTS_PATH}/saved`,
        params,
        "posts",
        enabled,
        true,
    );
}

export function useReadingHistory(
    params?: CursorRequest & { categorySlug?: string },
    enabled = true,
) {
    return useCursorFeed<ListPostsResponse, PostDto>(
        `${POSTS_PATH}/history`,
        params,
        "posts",
        enabled,
        true,
    );
}

export function useSavePost() {
    return useSWRMutation<PostInteractionResponse, Error, string, number>(
        `${POSTS_PATH}/saved`,
        async (_url, { arg: id }) => {
            const response = await privateApi.post<PostInteractionResponse>(
                `${POSTS_PATH}/${id}/saved`,
            );
            return response.data;
        },
    );
}

export function useUnsavePost() {
    return useSWRMutation<PostInteractionResponse, Error, string, number>(
        `${POSTS_PATH}/saved`,
        async (_url, { arg: id }) => {
            const response = await privateApi.delete<PostInteractionResponse>(
                `${POSTS_PATH}/${id}/saved`,
            );
            return response.data;
        },
    );
}

export async function recordPostView(postId: number): Promise<boolean> {
    const api = tokenStorage.getAccessToken() ? privateApi : publicApi;
    const response = await api.post<PostInteractionResponse>(
        `${POSTS_PATH}/${postId}/view`,
    );
    return response.data.success;
}

export async function recordReadingProgress(
    postId: number,
    progress: number,
): Promise<boolean> {
    const response = await privateApi.post<PostInteractionResponse>(
        `${POSTS_PATH}/${postId}/progress`,
        { progress },
    );
    return response.data.success;
}

/** Hook: Admin tạo bài viết mới */
export function useCreatePost() {
    return useSWRMutation<{ post: PostDto }, Error, string, CreatePostRequest>(
        ADMIN_POSTS_PATH,
        async (url, { arg }) => {
            const res = await privateApi.post<{ post: PostDto }>(
                url,
                arg as unknown as Record<string, unknown>,
            );
            return res.data;
        },
    );
}

/** Hook: Admin cập nhật bài viết */
export function useUpdatePost() {
    return useSWRMutation<{ post: PostDto }, Error, string, UpdatePostRequest>(
        ADMIN_POSTS_PATH,
        async (url, { arg }) => {
            const { id, ...body } = arg;
            const res = await privateApi.put<{ post: PostDto }>(
                `${url}/${id}`,
                body,
            );
            return res.data;
        },
    );
}

/** Hook: Admin xoá một bài viết */
export function useDeletePost() {
    return useSWRMutation<{ success: boolean }, Error, string, number>(
        ADMIN_POSTS_PATH,
        async (url, { arg: id }) => {
            const res = await privateApi.delete<{ success: boolean }>(
                `${url}/${id}`,
            );
            return res.data;
        },
    );
}

/** Hook: Admin xoá nhiều bài viết */
export function useDeleteManyPosts() {
    return useSWRMutation<{ deletedCount: number }, Error, string, number[]>(
        ADMIN_POSTS_PATH,
        async (url, { arg: ids }) => {
            const token =
                typeof window !== "undefined"
                    ? localStorage.getItem("access_token")
                    : null;
            const res = await fetch(`${url}/batch`, {
                method: "DELETE",
                headers: {
                    "Content-Type": "application/json",
                    ...(token ? { Authorization: `Bearer ${token}` } : {}),
                },
                body: JSON.stringify({ ids }),
            });
            if (!res.ok) {
                const err = await res.json().catch(() => null);
                throw new Error(
                    err?.errors?.join("; ") || `Delete failed (${res.status})`,
                );
            }
            const json = await res.json();
            if (json.hasError)
                throw new Error(json.errors?.join("; ") || "Delete failed");
            return json.data as { deletedCount: number };
        },
    );
}
