import type { ListSeriesRequest } from "../libs/api/types";
import type { ExportFormat } from "./exportJobs";
import {
    createTaxonomyExport,
    createTaxonomyExportPayload,
    trackTaxonomyExportJob,
} from "./taxonomyExport";

export const SERIES_EXPORT_PATH = "/api/posts/series/export/jobs";
export type SeriesExportFilters = Pick<
    ListSeriesRequest,
    "search" | "isActive" | "createdAtFrom" | "createdAtTo"
>;

export const createSeriesExportPayload = createTaxonomyExportPayload;

export function createSeriesExport(
    filters: SeriesExportFilters,
    format: ExportFormat,
) {
    return createTaxonomyExport(SERIES_EXPORT_PATH, filters, format);
}

export const trackSeriesExportJob = trackTaxonomyExportJob;

