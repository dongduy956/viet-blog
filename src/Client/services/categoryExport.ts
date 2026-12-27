import type { ListCategoriesRequest } from "../libs/api/types";
import type { ExportFormat } from "./exportJobs";
import {
    createTaxonomyExport,
    createTaxonomyExportPayload,
    trackTaxonomyExportJob,
} from "./taxonomyExport";

export const CATEGORY_EXPORT_PATH = "/api/posts/categories/export/jobs";
export type CategoryExportFilters = Pick<
    ListCategoriesRequest,
    "search" | "isActive" | "createdAtFrom" | "createdAtTo"
>;

export const createCategoryExportPayload = createTaxonomyExportPayload;

export function createCategoryExport(
    filters: CategoryExportFilters,
    format: ExportFormat,
) {
    return createTaxonomyExport(CATEGORY_EXPORT_PATH, filters, format);
}

export const trackCategoryExportJob = trackTaxonomyExportJob;

