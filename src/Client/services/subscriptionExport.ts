import type { SubscriberParams } from "@/libs/api";
import { privateApi } from "@/libs/api";
import {
    trackExportJob,
    type ExportFormat,
    type ExportJob,
} from "./exportJobs";

export type SubscriptionExportKind = "newsletter" | "telegram";
export type SubscriptionExportFilters = Pick<
    SubscriberParams,
    "search" | "isActive" | "subscribedAtFrom" | "subscribedAtTo"
>;

const paths: Record<SubscriptionExportKind, string> = {
    newsletter: "/api/notifications/newsletter/subscriptions/export/jobs",
    telegram: "/api/notifications/telegram/subscriptions/export/jobs",
};

export function createSubscriptionExportPayload(
    filters: SubscriptionExportFilters,
    format: ExportFormat,
) {
    return {
        format,
        search: filters.search?.trim() || undefined,
        isActive: filters.isActive,
        subscribedAtFrom: filters.subscribedAtFrom,
        subscribedAtTo: filters.subscribedAtTo,
    };
}

export async function createSubscriptionExport(
    kind: SubscriptionExportKind,
    filters: SubscriptionExportFilters,
    format: ExportFormat,
) {
    const response = await privateApi.post<ExportJob>(
        paths[kind],
        createSubscriptionExportPayload(filters, format),
    );
    return response.data;
}

export function trackSubscriptionExportJob(job: ExportJob) {
    trackExportJob(job);
}
