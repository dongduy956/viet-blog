import { privateApi } from "../libs/api/base";
import { trackExportJob, type ExportFormat, type ExportJob } from "./exportJobs";

export interface TaxonomyExportFilters {
    search?: string;
    isActive?: boolean;
    createdAtFrom?: string;
    createdAtTo?: string;
}

export function createTaxonomyExportPayload(
    filters: TaxonomyExportFilters,
    format: ExportFormat = "csv",
) {
    return {
        format,
        search: filters.search?.trim() || undefined,
        isActive: filters.isActive,
        createdAtFrom: filters.createdAtFrom,
        createdAtTo: filters.createdAtTo,
    };
}

export async function createTaxonomyExport(
    path: string,
    filters: TaxonomyExportFilters,
    format: ExportFormat,
) {
    const response = await privateApi.post<ExportJob>(
        path,
        createTaxonomyExportPayload(filters, format),
    );
    return response.data;
}

export function trackTaxonomyExportJob(job: ExportJob) {
    trackExportJob(job);
}
