import type { SWRConfiguration } from "swr";
import useSWRMutation from "swr/mutation";
import { privateApi, publicApi, usePrivateApi, usePublicApi } from "@/libs/api";
import { createPublicBatch } from "@/libs/publicBatch";

export interface MediaFileResponse {
    id: number;
    url: string;
    fileName: string;
    mimeType: string;
    fileSize: number;
    width: number;
    height: number;
    altText: string;
    caption: string;
}

export interface MediaFileListItem extends MediaFileResponse {
    uploaderId: number;
    originalFileName: string;
    createdAt: string;
}

export interface ListMediaFilesResponse {
    files: MediaFileListItem[];
    before: string | null;
    after: string | null;
    totalCount: number;
}

export interface ListMediaFilesRequest {
    before?: string;
    after?: string;
    limit?: number;
    search?: string;
    mimeType?: string;
    uploaderId?: number;
}

export interface UploadMediaRequest {
    file: File;
    altText?: string;
    caption?: string;
}

export interface UploadMediaResponse {
    id: number;
    url: string;
    fileName: string;
    mimeType: string;
    fileSize: number;
}

export const getMediaUrls = createPublicBatch<string>(async ids => {
    const query = new URLSearchParams({ ids: ids.join(",") });
    const response = await publicApi.get<{ urls?: Record<number, string> }>(`/api/media/urls?${query}`);
    return response.data.urls ?? {};
});

export function useMediaFile(id?: number | null) {
    return usePublicApi<MediaFileResponse>(id && id > 0 ? `/api/media/${id}` : null, {
        shouldRetryOnError: false,
    });
}

export function useMediaFiles(
    params?: ListMediaFilesRequest,
    config?: SWRConfiguration<ListMediaFilesResponse>,
) {
    const searchParams = new URLSearchParams();
    if (params?.before) searchParams.set("before", params.before);
    if (params?.after) searchParams.set("after", params.after);
    if (params?.limit) searchParams.set("limit", String(params.limit));
    if (params?.search) searchParams.set("search", params.search);
    if (params?.mimeType) searchParams.set("mimeType", params.mimeType);
    if (params?.uploaderId) searchParams.set("uploaderId", String(params.uploaderId));
    const query = searchParams.toString();
    return usePrivateApi<ListMediaFilesResponse>(`/api/media${query ? `?${query}` : ""}`, config);
}

export function useUploadMedia() {
    return useSWRMutation<UploadMediaResponse, Error, string, UploadMediaRequest>(
        "/api/media/upload",
        async (url, { arg }) => {
            const form = new FormData();
            form.append("fileContent", arg.file, arg.file.name);
            form.append("fileName", arg.file.name);
            form.append("mimeType", arg.file.type || "application/octet-stream");
            if (arg.altText) form.append("altText", arg.altText);
            if (arg.caption) form.append("caption", arg.caption);
            const response = await privateApi.post<UploadMediaResponse>(
                url,
                form,
            );
            return response.data;
        },
    );
}

export function useDeleteMedia() {
    return useSWRMutation<{ success: boolean }, Error, string, number>(
        "/api/media",
        async (url, { arg: id }) => {
            const response = await privateApi.delete<{ success: boolean }>(`${url}/${id}`);
            return response.data;
        },
    );
}
