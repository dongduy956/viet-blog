import { privateApi } from "../libs/api/base";
import type { AdminListPostsRequest } from "../libs/api/types";
import {
    trackExportJob,
    type ExportFormat,
    type ExportJob,
} from "./exportJobs";

export const POST_EXPORT_PATH = "/api/posts/export/jobs";

export type PostExportFilters = Pick<
    AdminListPostsRequest,
    | "search"
    | "authorIds"
    | "categoryIds"
    | "statuses"
    | "isFeatured"
    | "tagIds"
    | "seriesIds"
    | "createdAtFrom"
    | "createdAtTo"
    | "publishedAtFrom"
    | "publishedAtTo"
>;

function unique<T>(values?: T[]) {
    return values?.length ? [...new Set(values)] : undefined;
}

export function createPostExportPayload(
    filters: PostExportFilters,
    format: ExportFormat = "csv",
) {
    return {
        format,
        search: filters.search?.trim() || undefined,
        authorIds: unique(filters.authorIds),
        categoryIds: unique(filters.categoryIds),
        statuses: unique(
            filters.statuses?.map((status) => status.trim()).filter(Boolean),
        ),
        isFeatured: filters.isFeatured,
        tagIds: unique(filters.tagIds),
        seriesIds: unique(filters.seriesIds),
        createdAtFrom: filters.createdAtFrom,
        createdAtTo: filters.createdAtTo,
        publishedAtFrom: filters.publishedAtFrom,
        publishedAtTo: filters.publishedAtTo,
    };
}

export async function createPostExport(
    filters: PostExportFilters,
    format: ExportFormat,
) {
    const response = await privateApi.post<ExportJob>(
        POST_EXPORT_PATH,
        createPostExportPayload(filters, format),
    );
    return response.data;
}

export function trackPostExportJob(job: ExportJob) {
    trackExportJob(job);
}

