import { privateApi } from "../libs/api/base";
import type { ListUsersRequest } from "../libs/api/types";
import {
    trackExportJob,
    type ExportFormat,
    type ExportJob,
} from "./exportJobs";

export const USER_EXPORT_PATH = "/api/users/export/jobs";

export type UserExportFilters = Pick<
    ListUsersRequest,
    "search" | "isActive" | "roleIds" | "createdAtFrom" | "createdAtTo"
>;

export function createUserExportPayload(
    filters: UserExportFilters,
    format: ExportFormat = "csv",
) {
    return {
        format,
        search: filters.search?.trim() || undefined,
        isActive: filters.isActive,
        roleIds: filters.roleIds?.length
            ? [...new Set(filters.roleIds)]
            : undefined,
        createdAtFrom: filters.createdAtFrom,
        createdAtTo: filters.createdAtTo,
    };
}

export async function createUserExport(
    filters: UserExportFilters,
    format: ExportFormat,
) {
    const response = await privateApi.post<ExportJob>(
        USER_EXPORT_PATH,
        createUserExportPayload(filters, format),
    );
    return response.data;
}

export function trackUserExportJob(job: ExportJob) {
    trackExportJob(job);
}

