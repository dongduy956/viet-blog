import { privateApi, usePrivateApi, type BatchDeletionResult } from "@/libs/api";
import type { SWRConfiguration } from "swr";
import useSWRMutation from "swr/mutation";
import type { ExportFormat, ExportJob } from "./exportJobs";

export const BROADCASTS_PATH = "/api/jobs/broadcasts";
export const BROADCAST_PREVIEW_PATH = `${BROADCASTS_PATH}/preview`;

export type BroadcastChannel = "email" | "sms" | "zns" | "telegram";
export type BroadcastJobStatus = "Pending" | "Processing" | "Completed" | "Failed" | "Cancelled";

export interface BroadcastRecipientInput {
  subscriberId: number;
  address: string;
  displayName?: string;
}

export interface CreateBroadcastPayload {
  channel: BroadcastChannel;
  subject: string;
  content: string;
  recipients: BroadcastRecipientInput[];
  scheduledAt?: string;
}

export interface PreviewBroadcastPayload {
  channel: BroadcastChannel;
  subject: string;
  content: string;
  recipientAddress: string;
  recipientDisplayName?: string;
}

export interface BroadcastPreview {
  subject: string;
  content: string;
}

export interface BroadcastFailure {
  address: string;
  error: string;
}

export interface BroadcastJobResult {
  total: number;
  succeeded: number;
  failed: number;
  failures: BroadcastFailure[];
}

export interface BroadcastJob {
  id: string;
  jobType: string;
  resourceType: string;
  format: string;
  status: BroadcastJobStatus;
  rowsWritten: number;
  attempts: number;
  error: string;
  resultJson: string;
  createdAt: string;
  scheduledAt?: string;
  startedAt?: string;
  completedAt?: string;
}

export interface BroadcastListParams {
  before?: string;
  after?: string;
  limit?: number;
  jobId?: string;
  status?: BroadcastJobStatus;
  isScheduled?: boolean;
  createdAtFrom?: string;
  createdAtTo?: string;
}

export type BroadcastExportFilters = Omit<
  BroadcastListParams,
  "before" | "after" | "limit"
>;

export interface BroadcastRecord {
  id: string;
  channel: BroadcastChannel;
  subject: string;
  recipientCount: number;
  requestedBy: number;
  requestedByName?: string;
  status: BroadcastJobStatus;
  rowsWritten: number;
  attempts: number;
  error: string;
  resultJson: string;
  scheduledAt?: string;
  createdAt: string;
  startedAt?: string;
  completedAt?: string;
  succeeded: number;
  failed: number;
}

export interface BroadcastCatalog {
  broadcasts: BroadcastRecord[];
  before: string;
  after: string;
}

export interface BroadcastDetail {
  broadcast: BroadcastRecord;
  content: string;
  recipients: BroadcastRecipientInput[];
}

export interface BroadcastJobSocketMessage {
  type?: "ready" | "broadcast-job-changed" | "broadcast-job-missing";
  jobId?: string;
  requestedBy?: number;
  status?: BroadcastJobStatus;
  channel?: string;
  subject?: string;
  recipientCount?: number | null;
  rowsWritten?: number;
  attempts?: number;
  error?: string;
  resultJson?: string;
  scheduledAt?: string | null;
  createdAt?: string;
  updatedAt?: string;
  startedAt?: string | null;
  completedAt?: string | null;
  succeeded?: number;
  failed?: number;
}

type BroadcastJobResponse = Omit<BroadcastJob, "id"> & { id: string | number };
type BroadcastRecordResponse = Omit<BroadcastRecord, "id"> & { id: string | number };
type BroadcastCatalogResponse = Omit<BroadcastCatalog, "broadcasts"> & {
  broadcasts: BroadcastRecordResponse[];
};
type BroadcastDetailResponse = Omit<BroadcastDetail, "broadcast"> & {
  broadcast: BroadcastRecordResponse;
};

function normalizeJob(job?: BroadcastJobResponse | null): BroadcastJob {
  const raw = (job ?? {}) as Record<string, unknown>;
  const rawStatus = (raw.status ?? raw.Status ?? "Pending") as BroadcastJobStatus;
  const status: BroadcastJobStatus =
    rawStatus === "Processing" || rawStatus === "Completed" || rawStatus === "Failed" || rawStatus === "Cancelled"
      ? rawStatus
      : "Pending";

  return {
    id: String(raw.id ?? raw.Id ?? ""),
    jobType: String(raw.jobType ?? raw.JobType ?? ""),
    resourceType: String(raw.resourceType ?? raw.ResourceType ?? ""),
    format: String(raw.format ?? raw.Format ?? ""),
    status,
    rowsWritten: Number(raw.rowsWritten ?? raw.RowsWritten ?? 0) || 0,
    attempts: Number(raw.attempts ?? raw.Attempts ?? 0) || 0,
    error: String(raw.error ?? raw.Error ?? ""),
    resultJson: String(raw.resultJson ?? raw.ResultJson ?? ""),
    createdAt: String(raw.createdAt ?? raw.CreatedAt ?? ""),
    scheduledAt: (raw.scheduledAt ?? raw.ScheduledAt) ? String(raw.scheduledAt ?? raw.ScheduledAt) : undefined,
    startedAt: (raw.startedAt ?? raw.StartedAt) ? String(raw.startedAt ?? raw.StartedAt) : undefined,
    completedAt: (raw.completedAt ?? raw.CompletedAt) ? String(raw.completedAt ?? raw.CompletedAt) : undefined,
  };
}

function normalizeBroadcast(record?: BroadcastRecordResponse | null): BroadcastRecord {
  const raw = (record ?? {}) as Record<string, unknown>;
  const rawStatus = (raw.status ?? raw.Status ?? "Pending") as BroadcastJobStatus;
  const status: BroadcastJobStatus =
    rawStatus === "Processing" || rawStatus === "Completed" || rawStatus === "Failed" || rawStatus === "Cancelled"
      ? rawStatus
      : "Pending";
  const channel = String(raw.channel ?? raw.Channel ?? "email").toLowerCase() as BroadcastChannel;

  return {
    id: String(raw.id ?? raw.Id ?? ""),
    channel: channel === "telegram" || channel === "sms" || channel === "zns" ? channel : "email",
    subject: String(raw.subject ?? raw.Subject ?? ""),
    recipientCount: Number(raw.recipientCount ?? raw.RecipientCount ?? 0) || 0,
    requestedBy: Number(raw.requestedBy ?? raw.RequestedBy ?? 0) || 0,
    requestedByName: (raw.requestedByName ?? raw.RequestedByName)
      ? String(raw.requestedByName ?? raw.RequestedByName)
      : undefined,
    status,
    rowsWritten: Number(raw.rowsWritten ?? raw.RowsWritten ?? 0) || 0,
    attempts: Number(raw.attempts ?? raw.Attempts ?? 0) || 0,
    error: String(raw.error ?? raw.Error ?? ""),
    resultJson: String(raw.resultJson ?? raw.ResultJson ?? ""),
    scheduledAt: (raw.scheduledAt ?? raw.ScheduledAt) ? String(raw.scheduledAt ?? raw.ScheduledAt) : undefined,
    createdAt: String(raw.createdAt ?? raw.CreatedAt ?? ""),
    startedAt: (raw.startedAt ?? raw.StartedAt) ? String(raw.startedAt ?? raw.StartedAt) : undefined,
    completedAt: (raw.completedAt ?? raw.CompletedAt) ? String(raw.completedAt ?? raw.CompletedAt) : undefined,
    succeeded: Number(raw.succeeded ?? raw.Succeeded ?? 0) || 0,
    failed: Number(raw.failed ?? raw.Failed ?? 0) || 0,
  };
}

function normalizeCatalog(catalog?: BroadcastCatalogResponse | null): BroadcastCatalog {
  const raw = (catalog ?? {}) as Record<string, unknown>;
  const rawList = raw.broadcasts ?? raw.Broadcasts ?? (Array.isArray(catalog) ? catalog : []);
  const broadcasts = Array.isArray(rawList)
    ? rawList.map((item) => normalizeBroadcast(item as BroadcastRecordResponse))
    : [];

  return {
    broadcasts,
    before: String(raw.before ?? raw.Before ?? ""),
    after: String(raw.after ?? raw.After ?? ""),
  };
}

function normalizeDetail(detail?: BroadcastDetailResponse | null): BroadcastDetail {
  const raw = (detail ?? {}) as Record<string, unknown>;
  const rawBroadcast = (raw.broadcast ?? raw.Broadcast) as BroadcastRecordResponse | undefined;
  const rawRecipients = raw.recipients ?? raw.Recipients;
  const recipients: BroadcastRecipientInput[] = Array.isArray(rawRecipients)
    ? rawRecipients.map((item) => {
        const r = (item ?? {}) as Record<string, unknown>;
        return {
          subscriberId: Number(r.subscriberId ?? r.SubscriberId ?? 0) || 0,
          address: String(r.address ?? r.Address ?? ""),
          displayName: (r.displayName ?? r.DisplayName) ? String(r.displayName ?? r.DisplayName) : undefined,
        };
      })
    : [];

  return {
    broadcast: normalizeBroadcast(rawBroadcast),
    content: String(raw.content ?? raw.Content ?? ""),
    recipients,
  };
}

function broadcastsKey(params: BroadcastListParams) {
  const query = new URLSearchParams();
  if (params.before) query.set("before", params.before);
  if (params.after) query.set("after", params.after);
  if (params.limit != null) query.set("limit", String(params.limit));
  if (params.jobId) query.set("jobId", params.jobId);
  if (params.status) query.set("status", params.status);
  if (params.isScheduled != null) {
    query.set("isScheduled", String(params.isScheduled));
  }
  if (params.createdAtFrom) query.set("createdAtFrom", params.createdAtFrom);
  if (params.createdAtTo) query.set("createdAtTo", params.createdAtTo);
  const queryString = query.toString();
  return queryString ? `${BROADCASTS_PATH}?${queryString}` : BROADCASTS_PATH;
}

export function broadcastJobSocketUrl() {
  const realtimeUrl = process.env.NEXT_PUBLIC_JOBS_REALTIME_URL?.trim() || "http://localhost:5006";
  const url = new URL("/ws/broadcasts", realtimeUrl);
  url.protocol = url.protocol === "https:" ? "wss:" : "ws:";
  return url.toString();
}

export function applyBroadcastJobSocketMessage<T extends BroadcastJob | BroadcastRecord>(
  current: T,
  message: BroadcastJobSocketMessage,
): T {
  if (message.type !== "broadcast-job-changed" || message.jobId !== current.id) return current;

  const status = message.status === "Processing" || message.status === "Completed" || message.status === "Failed" || message.status === "Cancelled"
    ? message.status
    : message.status === "Pending"
      ? "Pending"
      : current.status;
  const rowsWritten = finiteNumber(message.rowsWritten, current.rowsWritten);
  const attempts = finiteNumber(message.attempts, current.attempts);
  const common = {
    ...current,
    status,
    rowsWritten,
    attempts,
    error: message.error === undefined ? current.error : message.error,
    resultJson: message.resultJson === undefined ? current.resultJson : message.resultJson,
    createdAt: message.createdAt || current.createdAt,
    scheduledAt: optionalSocketDate(message.scheduledAt, current.scheduledAt),
    startedAt: optionalSocketDate(message.startedAt, current.startedAt),
    completedAt: optionalSocketDate(message.completedAt, current.completedAt),
  };

  if ("channel" in current) {
    const channel = normalizeSocketChannel(message.channel) ?? current.channel;
    return {
      ...common,
      channel,
      subject: message.subject || current.subject,
      recipientCount: finiteNumber(message.recipientCount, current.recipientCount),
      requestedBy: finiteNumber(message.requestedBy, current.requestedBy),
      succeeded: finiteNumber(message.succeeded, current.succeeded),
      failed: finiteNumber(message.failed, current.failed),
    } as T;
  }

  return {
    ...common,
    format: normalizeSocketChannel(message.channel) ?? current.format,
  } as T;
}

function normalizeSocketChannel(value?: string): BroadcastChannel | undefined {
  const channel = value?.toLowerCase();
  return channel === "email" || channel === "sms" || channel === "zns" || channel === "telegram"
    ? channel
    : undefined;
}

function finiteNumber(value: number | null | undefined, fallback: number) {
  return typeof value === "number" && Number.isFinite(value) ? value : fallback;
}

function optionalSocketDate(value: string | null | undefined, fallback?: string) {
  return value === undefined ? fallback : value || undefined;
}

export async function createBroadcast(
  payload: CreateBroadcastPayload,
): Promise<BroadcastJob> {
  const response = await privateApi.post<BroadcastJobResponse, CreateBroadcastPayload>(
    BROADCASTS_PATH,
    payload,
  );
  return normalizeJob(response.data);
}

export async function previewBroadcast(
  payload: PreviewBroadcastPayload,
): Promise<BroadcastPreview> {
  const response = await privateApi.post<BroadcastPreview, PreviewBroadcastPayload>(
    BROADCAST_PREVIEW_PATH,
    payload,
  );
  return response.data;
}

export async function getBroadcastJob(id: string): Promise<BroadcastJob> {
  const response = await privateApi.get<BroadcastJobResponse>(
    `/api/jobs/${encodeURIComponent(id)}`,
  );
  return normalizeJob(response.data);
}

export async function listBroadcasts(
  params: BroadcastListParams,
): Promise<BroadcastCatalog> {
  const response = await privateApi.get<BroadcastCatalogResponse>(broadcastsKey(params));
  return normalizeCatalog(response.data);
}

export async function createBroadcastExport(
  filters: BroadcastExportFilters,
  format: ExportFormat,
): Promise<ExportJob> {
  const response = await privateApi.post<ExportJob>(
    `${BROADCASTS_PATH}/export/jobs`,
    {
      format,
      jobId: filters.jobId?.trim() || undefined,
      status: filters.status,
      isScheduled: filters.isScheduled,
      createdAtFrom: filters.createdAtFrom,
      createdAtTo: filters.createdAtTo,
    },
  );
  return response.data;
}

export async function getBroadcastDetail(id: string): Promise<BroadcastDetail> {
  const response = await privateApi.get<BroadcastDetailResponse>(
    `${BROADCASTS_PATH}/${encodeURIComponent(id)}`,
  );
  return normalizeDetail(response.data);
}

export function useBroadcasts(
  params: BroadcastListParams,
  swrConfig?: SWRConfiguration<BroadcastCatalogResponse>,
) {
  const effectiveConfig: SWRConfiguration<BroadcastCatalogResponse> | undefined = swrConfig
    ? {
        ...swrConfig,
        refreshInterval:
          typeof swrConfig.refreshInterval === "function"
            ? (latest) =>
                (swrConfig.refreshInterval as (data?: BroadcastCatalog) => number)(
                  latest ? normalizeCatalog(latest) : undefined,
                )
            : swrConfig.refreshInterval,
      }
    : undefined;

  const response = usePrivateApi<BroadcastCatalogResponse>(broadcastsKey(params), effectiveConfig);
  return {
    ...response,
    data: response.data ? normalizeCatalog(response.data) : undefined,
  };
}

export function useBroadcastDetail(
  id?: string,
  swrConfig?: SWRConfiguration<BroadcastDetailResponse>,
) {
  const effectiveConfig: SWRConfiguration<BroadcastDetailResponse> | undefined = swrConfig
    ? {
        ...swrConfig,
        refreshInterval:
          typeof swrConfig.refreshInterval === "function"
            ? (latest) =>
                (swrConfig.refreshInterval as (data?: BroadcastDetail) => number)(
                  latest ? normalizeDetail(latest) : undefined,
                )
            : swrConfig.refreshInterval,
      }
    : undefined;

  const response = usePrivateApi<BroadcastDetailResponse>(
    id ? `${BROADCASTS_PATH}/${encodeURIComponent(id)}` : null,
    effectiveConfig,
  );
  return {
    ...response,
    data: response.data ? normalizeDetail(response.data) : undefined,
  };
}

export function useDeleteBroadcast() {
  return useSWRMutation<{ success: boolean }, Error, string, string>(
    BROADCASTS_PATH,
    async (_url, { arg: id }) => {
      const response = await privateApi.delete<{ success: boolean }>(
        `${BROADCASTS_PATH}/${encodeURIComponent(id)}`,
      );
      return response.data;
    },
  );
}

export function useDeleteManyBroadcasts() {
  return useSWRMutation<BatchDeletionResult, Error, string, string[]>(
    `${BROADCASTS_PATH}/batch`,
    async (url, { arg: ids }) => {
      const response = await privateApi.deleteWithBody<
        BatchDeletionResult,
        { ids: string[] }
      >(url, { ids });
      return response.data;
    },
  );
}

export function parseBroadcastJobResult(
  resultJson?: string,
): BroadcastJobResult | null {
  if (!resultJson) return null;

  try {
    const value = JSON.parse(resultJson) as Record<string, unknown>;
    const readNumber = (camelCase: string, pascalCase: string) => {
      const raw = value[camelCase] ?? value[pascalCase];
      return typeof raw === "number" && Number.isFinite(raw) ? raw : 0;
    };
    const rawFailures = value.failures ?? value.Failures;
    const failures = Array.isArray(rawFailures)
      ? rawFailures.flatMap((item) => {
          if (!item || typeof item !== "object") return [];
          const failure = item as Record<string, unknown>;
          const address = failure.address ?? failure.Address;
          const error = failure.error ?? failure.Error;
          return typeof address === "string" && typeof error === "string"
            ? [{ address, error }]
            : [];
        })
      : [];

    return {
      total: readNumber("total", "Total"),
      succeeded: readNumber("succeeded", "Succeeded"),
      failed: readNumber("failed", "Failed"),
      failures,
    };
  } catch {
    return null;
  }
}

/** Only works while nothing was sent yet. */
export async function cancelBroadcast(id: string) {
  await privateApi.post(`${BROADCASTS_PATH}/${encodeURIComponent(id)}/cancel`, {});
}
