import { privateApi } from "../libs/api/base";
import type { AdminCommentParams } from "../libs/api/types";
import {
    trackExportJob,
    type ExportFormat,
    type ExportJob,
} from "./exportJobs";

export const COMMENT_EXPORT_PATH = "/api/admin/comments/export/jobs";

export type CommentExportFilters = Pick<
    AdminCommentParams,
    "search" | "status" | "postId" | "createdAtFrom" | "createdAtTo"
>;

export function createCommentExportPayload(
    filters: CommentExportFilters,
    format: ExportFormat = "csv",
) {
    return {
        format,
        search: filters.search?.trim() || undefined,
        status: filters.status,
        postId: filters.postId,
        createdAtFrom: filters.createdAtFrom,
        createdAtTo: filters.createdAtTo,
    };
}

export async function createCommentExport(
    filters: CommentExportFilters,
    format: ExportFormat,
) {
    const response = await privateApi.post<ExportJob>(
        COMMENT_EXPORT_PATH,
        createCommentExportPayload(filters, format),
    );
    return response.data;
}

export function trackCommentExportJob(job: ExportJob) {
    trackExportJob(job);
}
