import type {
    AdminCommentParams,
    CommentBatchStatusUpdate,
    CommentDetail,
    CommentModerationResult,
    CommentStatusUpdate,
    DeleteCommentResult,
    ListCommentsResponse,
} from "@/libs/api";
import { privateApi, tokenStorage, usePrivateApi } from "@/libs/api";
import type { SWRConfiguration } from "swr";
import useSWRMutation from "swr/mutation";

export const ADMIN_COMMENTS_PATH = "/api/admin/comments";

function buildAdminCommentsKey(params: AdminCommentParams) {
    const query = new URLSearchParams();
    if (params.before) query.set("before", params.before);
    if (params.after) query.set("after", params.after);
    if (params.limit != null) query.set("limit", String(params.limit));
    if (params.search) query.set("search", params.search);
    if (params.status) query.set("status", params.status);
    if (params.reported) query.set("reported", "true");
    if (params.postId != null) query.set("postId", String(params.postId));
    if (params.createdAtFrom) query.set("createdAtFrom", params.createdAtFrom);
    if (params.createdAtTo) query.set("createdAtTo", params.createdAtTo);

    const queryString = query.toString();
    return queryString
        ? `${ADMIN_COMMENTS_PATH}?${queryString}`
        : ADMIN_COMMENTS_PATH;
}

export function useAdminComments(
    params: AdminCommentParams,
    swrConfig?: SWRConfiguration<ListCommentsResponse>,
) {
    return usePrivateApi<ListCommentsResponse>(
        buildAdminCommentsKey(params),
        swrConfig,
    );
}

export function useUpdateCommentStatus() {
    return useSWRMutation<CommentDetail, Error, string, CommentStatusUpdate>(
        ADMIN_COMMENTS_PATH,
        async (_url, { arg }) => {
            const response = await privateApi.patch<CommentDetail>(
                `${ADMIN_COMMENTS_PATH}/${arg.id}/status`,
                { status: arg.status },
            );
            return response.data;
        },
    );
}

export function useUpdateCommentStatuses() {
    return useSWRMutation<
        CommentModerationResult,
        Error,
        string,
        CommentBatchStatusUpdate
    >(`${ADMIN_COMMENTS_PATH}/batch/status`, async (url, { arg }) => {
        const response = await privateApi.patch<CommentModerationResult>(url, arg as unknown as Record<string, unknown>);
        return response.data;
    });
}

export function useDeleteComment() {
    return useSWRMutation<DeleteCommentResult, Error, string, number>(
        ADMIN_COMMENTS_PATH,
        async (_url, { arg: id }) => {
            const response = await privateApi.delete<DeleteCommentResult>(
                `${ADMIN_COMMENTS_PATH}/${id}`,
            );
            return response.data;
        },
    );
}

export function useDeleteComments() {
    return useSWRMutation<{ deletedCount: number }, Error, string, number[]>(
        `${ADMIN_COMMENTS_PATH}/batch`,
        async (url, { arg: ids }) => {
            const token = tokenStorage.getAccessToken();
            const response = await fetch(url, {
                method: "DELETE",
                headers: {
                    "Content-Type": "application/json",
                    ...(token ? { Authorization: `Bearer ${token}` } : {}),
                },
                body: JSON.stringify({ ids }),
            });
            const result = await response.json().catch(() => null);
            if (!response.ok || result?.hasError) {
                throw new Error(
                    result?.errors?.join("; ") ||
                        `Delete failed (${response.status})`,
                );
            }
            return result.data as { deletedCount: number };
        },
    );
}
