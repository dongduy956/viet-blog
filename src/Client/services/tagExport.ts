import type { ListTagsRequest } from "../libs/api/types";
import type { ExportFormat } from "./exportJobs";
import {
    createTaxonomyExport,
    createTaxonomyExportPayload,
    trackTaxonomyExportJob,
} from "./taxonomyExport";

export const TAG_EXPORT_PATH = "/api/posts/tags/export/jobs";
export type TagExportFilters = Pick<
    ListTagsRequest,
    "search" | "isActive" | "createdAtFrom" | "createdAtTo"
>;

export const createTagExportPayload = createTaxonomyExportPayload;

export function createTagExport(
    filters: TagExportFilters,
    format: ExportFormat,
) {
    return createTaxonomyExport(TAG_EXPORT_PATH, filters, format);
}

export const trackTagExportJob = trackTaxonomyExportJob;

