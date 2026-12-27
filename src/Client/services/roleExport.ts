import { privateApi } from "../libs/api/base";
import type { ListRolesRequest } from "../libs/api/types";
import {
    EXPORT_JOB_TRACKED_EVENT,
    downloadExportJob,
    exportJobSocketUrl,
    exportFileName as getExportFileName,
    getExportJob,
    readTrackedExportJobs,
    removeTrackedExportJob,
    saveExportResponse as saveGenericExportResponse,
    trackExportJob,
    type ExportFormat,
    type ExportJob,
    type TrackedExportJob,
} from "./exportJobs";

export const ROLE_EXPORT_PATH = "/api/roles/export/jobs";
export const ROLE_EXPORT_TRACKED_EVENT = EXPORT_JOB_TRACKED_EVENT;
export type { ExportFormat } from "./exportJobs";
export type RoleExportJob = ExportJob;
export type TrackedRoleExportJob = TrackedExportJob;

export type RoleExportFilters = Pick<
    ListRolesRequest,
    "search" | "isSystem" | "isActive" | "createdAtFrom" | "createdAtTo"
>;

export function createRoleExportPayload(
    filters: RoleExportFilters,
    format: ExportFormat = "csv",
) {
    return {
        format,
        search: filters.search?.trim() || undefined,
        isSystem: filters.isSystem,
        isActive: filters.isActive,
        createdAtFrom: filters.createdAtFrom,
        createdAtTo: filters.createdAtTo,
    };
}

export async function createRoleExport(
    filters: RoleExportFilters,
    format: ExportFormat,
) {
    const response = await privateApi.post<RoleExportJob>(
        ROLE_EXPORT_PATH,
        createRoleExportPayload(filters, format),
    );
    return response.data;
}

export function getRoleExportJob(id: string) {
    return getExportJob(id);
}

export function downloadRoleExportJob(id: string) {
    return downloadExportJob(id, "roles");
}

export function trackRoleExportJob(job: RoleExportJob) {
    trackExportJob(job);
}

export function readTrackedRoleExportJobs() {
    return readTrackedExportJobs().filter(
        (job) => job.resourceType === "roles",
    );
}

export function removeTrackedRoleExportJob(id: string) {
    removeTrackedExportJob(id);
}

export function roleExportSocketUrl() {
    return exportJobSocketUrl();
}

export function exportFileName(
    disposition: string | null,
    fallback = "roles.csv",
) {
    return getExportFileName(disposition, fallback);
}

interface SaveFileHandle {
    createWritable(): Promise<WritableStream<Uint8Array>>;
}

export function saveExportResponse(
    response: Response,
    handle?: SaveFileHandle,
    signal?: AbortSignal,
) {
    return saveGenericExportResponse(response, handle, signal, "roles");
}

