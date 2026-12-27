import { privateApi } from "../libs/api/base";

export const EXPORT_JOB_TRACKED_EVENT = "devpulse:export-job-tracked";
const EXPORT_JOB_STORAGE_KEY = "devpulse_export_jobs";
const LEGACY_ROLE_EXPORT_STORAGE_KEY = "devpulse_role_export_jobs";
const MAX_TRACKING_AGE_MS = 24 * 60 * 60 * 1000;

export type ExportFormat = "csv" | "xlsx";
export type ExportJobStatus = "Pending" | "Processing" | "Completed" | "Failed";

export interface ExportJob {
    id: string;
    resourceType: string;
    format: ExportFormat;
    status: ExportJobStatus;
    rowsWritten: number;
    attempts: number;
    fileName: string;
    fileSize: number;
    error: string;
    createdAt: string;
    startedAt?: string;
    completedAt?: string;
}

export interface TrackedExportJob {
    id: string;
    resourceType: string;
    format: ExportFormat;
    createdAt: string;
}

export async function getExportJob(id: string) {
    return (await privateApi.get<ExportJob>(`/api/jobs/${encodeURIComponent(id)}`)).data;
}

export async function downloadExportJob(id: string, resourceType = "export") {
    const response = await privateApi.downloadGet(`/api/jobs/${encodeURIComponent(id)}/download`);
    await saveExportResponse(response.data, undefined, undefined, resourceType);
}

export function trackExportJob(job: ExportJob) {
    if (typeof window === "undefined") return;
    const trackedJob = toTrackedExportJob({ ...job, createdAt: job.createdAt || new Date().toISOString() });
    if (!trackedJob) throw new Error("Invalid export job.");
    const jobs = readTrackedExportJobs().filter((item) => item.id !== trackedJob.id);
    jobs.push(trackedJob);
    writeTrackedJobs(jobs);
    window.dispatchEvent(new CustomEvent(EXPORT_JOB_TRACKED_EVENT, { detail: { jobId: trackedJob.id } }));
}

export function readTrackedExportJobs(): TrackedExportJob[] {
    if (typeof window === "undefined") return [];
    const current = readStorage(EXPORT_JOB_STORAGE_KEY);
    const legacy = readStorage(LEGACY_ROLE_EXPORT_STORAGE_KEY, "roles");
    const cutoff = Date.now() - MAX_TRACKING_AGE_MS;
    const jobs = [...current, ...legacy]
        .filter((job) => {
            const createdAt = Date.parse(job.createdAt);
            return Number.isNaN(createdAt) || createdAt >= cutoff;
        })
        .filter((job, index, all) => all.findIndex((item) => item.id === job.id) === index);

    writeTrackedJobs(jobs);
    if (legacy.length > 0) localStorage.removeItem(LEGACY_ROLE_EXPORT_STORAGE_KEY);
    return jobs;
}

export function removeTrackedExportJob(id: string) {
    if (typeof window === "undefined") return;
    writeTrackedJobs(readTrackedExportJobs().filter((job) => job.id !== id));
}

export function exportJobSocketUrl() {
    const realtimeUrl = process.env.NEXT_PUBLIC_JOBS_REALTIME_URL?.trim() || "http://localhost:5006";
    const url = new URL("/ws/exports", realtimeUrl);
    url.protocol = url.protocol === "https:" ? "wss:" : "ws:";
    return url.toString();
}

export function exportFileName(disposition: string | null, fallback = "export.csv") {
    const encoded = disposition?.match(/filename\*=UTF-8''([^;]+)/i)?.[1];
    const plain = disposition?.match(/filename="?([^";]+)"?/i)?.[1];
    let name = plain || fallback;
    if (encoded) {
        try { name = decodeURIComponent(encoded); } catch { name = fallback; }
    }
    return name.replace(/[\\/\u0000-\u001f]/g, "_");
}

interface SaveFileHandle {
    createWritable(): Promise<WritableStream<Uint8Array>>;
}

export async function saveExportResponse(
    response: Response,
    handle?: SaveFileHandle,
    signal?: AbortSignal,
    fallbackBaseName = "export",
) {
    if (handle && response.body) {
        await response.body.pipeTo(await handle.createWritable(), { signal });
        return;
    }
    const blob = await response.blob();
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    const extension = response.headers.get("content-type")?.includes("spreadsheetml") ? "xlsx" : "csv";
    link.download = exportFileName(response.headers.get("content-disposition"), `${fallbackBaseName}.${extension}`);
    document.body.appendChild(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(url), 60_000);
}

function readStorage(key: string, fallbackResourceType?: string): TrackedExportJob[] {
    try {
        const parsed = JSON.parse(localStorage.getItem(key) ?? "[]") as unknown;
        if (!Array.isArray(parsed)) return [];
        return parsed.flatMap((value) => {
            const job = toTrackedExportJob(value, fallbackResourceType);
            return job ? [job] : [];
        });
    } catch {
        localStorage.removeItem(key);
        return [];
    }
}

function writeTrackedJobs(jobs: TrackedExportJob[]) {
    if (jobs.length === 0) localStorage.removeItem(EXPORT_JOB_STORAGE_KEY);
    else localStorage.setItem(EXPORT_JOB_STORAGE_KEY, JSON.stringify(jobs));
}

function toTrackedExportJob(value: unknown, fallbackResourceType?: string): TrackedExportJob | null {
    if (!value || typeof value !== "object") return null;
    const job = value as Record<string, unknown>;
    const resourceType = typeof job.resourceType === "string" ? job.resourceType : fallbackResourceType;
    const id = typeof job.id === "number" && Number.isSafeInteger(job.id) && job.id > 0 ? String(job.id) : job.id;
    if (typeof id !== "string" || !id || !resourceType ||
        (job.format !== "csv" && job.format !== "xlsx") || typeof job.createdAt !== "string") return null;
    return { id, resourceType, format: job.format, createdAt: job.createdAt };
}
