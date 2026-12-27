import { ApiError, tokenStorage } from "@/libs/api";
import { exportFileName } from "@/services/exportJobs";

export type ImportResource = "roles" | "users" | "posts" | "categories" | "series" | "tags";
export type ImportFormat = "csv" | "xlsx";

export interface ImportJob {
    id: string;
    resourceType: ImportResource;
    format: ImportFormat;
    status: string;
    progress: number;
    attempts: number;
    resultJson: string;
    error: string;
    errorFileName: string;
    errorFileSize: number;
    createdAt: string;
}

export interface TrackedImportJob {
    id: string;
    resourceType: ImportResource;
    format: ImportFormat;
    createdAt: string;
}

interface ImportUpload {
    id: string;
    resourceType: ImportResource;
    fileName: string;
    fileSize: number;
    uploadedSize: number;
    status: string;
}

interface PendingImportUpload {
    id: string;
    createdAt: string;
}

export const IMPORT_JOB_TRACKED_EVENT = "devpulse:import-job-tracked";
const STORAGE_KEY = "devpulse_import_jobs";
const UPLOAD_STORAGE_KEY = "devpulse_import_uploads";
const MAX_TRACKING_AGE_MS = 7 * 24 * 60 * 60 * 1000;
const MAX_PENDING_UPLOAD_AGE_MS = 24 * 60 * 60 * 1000;
const IMPORT_UPLOAD_CHUNK_BYTES = 8 * 1024 * 1024;
const IMPORT_UPLOAD_RETRY_LIMIT = 5;

function realtimeUrl(path: string) {
    const base = process.env.NEXT_PUBLIC_JOBS_REALTIME_URL?.trim() || "http://localhost:5006";
    return new URL(path, base).toString();
}

async function authorizedFetch(path: string, init: RequestInit = {}, retry = true): Promise<Response> {
    const accessToken = tokenStorage.getAccessToken();
    const headers = new Headers(init.headers);
    if (accessToken) headers.set("Authorization", `Bearer ${accessToken}`);
    const response = await fetch(realtimeUrl(path), { ...init, headers });
    if (response.status === 401 && retry && await tokenStorage.refreshTokens())
        return authorizedFetch(path, init, false);
    return response;
}

async function readResult<T>(response: Response): Promise<T> {
    const body = await response.json() as { data?: T; hasError?: boolean; errors?: string[] };
    if (!response.ok || body.hasError || body.data == null) {
        const message = body.errors?.[0] || `HTTP ${response.status}`;
        throw new ApiError(message, response.status, body);
    }
    return body.data;
}

export async function startImport(resourceType: ImportResource, file: File) {
    const fingerprint = uploadFingerprint(resourceType, file);
    let upload = await findPendingUpload(fingerprint, resourceType, file);
    if (!upload) {
        upload = await readResult<ImportUpload>(await authorizedFetch("/api/imports/uploads", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
                resourceType,
                fileName: file.name,
                contentType: file.type || "application/octet-stream",
                fileSize: file.size,
            }),
        }));
        rememberPendingUpload(fingerprint, upload.id);
    }

    if (upload.status !== "Sealed") {
        upload = await uploadInChunks(upload, file);
        upload = await sealImportUpload(upload, file);
    }
    const job = await readResult<ImportJob>(await authorizedFetch("/api/imports/jobs", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ uploadId: upload.id }),
    }));
    forgetPendingUpload(fingerprint);
    return job;
}

async function uploadInChunks(initial: ImportUpload, file: File): Promise<ImportUpload> {
    let upload = initial;
    let offset = upload.uploadedSize;
    let failures = 0;
    while (offset < file.size) {
        const end = Math.min(offset + IMPORT_UPLOAD_CHUNK_BYTES, file.size);
        try {
            upload = await readResult<ImportUpload>(await authorizedFetch(
                `/api/imports/uploads/${encodeURIComponent(upload.id)}`,
                {
                    method: "PUT",
                    headers: {
                        "Content-Type": "application/octet-stream",
                        "Upload-Offset": String(offset),
                    },
                    body: file.slice(offset, end),
                }));
            validateUpload(upload, file);
            if (upload.uploadedSize <= offset)
                throw new Error("The upload did not advance its persisted offset.");
            offset = upload.uploadedSize;
            failures = 0;
        } catch (error) {
            if (!isResumableUploadError(error) || failures >= IMPORT_UPLOAD_RETRY_LIMIT) throw error;
            failures++;
            await wait(250 * 2 ** (failures - 1));
            try {
                upload = await getImportUpload(upload.id);
                validateUpload(upload, file);
                offset = upload.uploadedSize;
                if (upload.status === "Sealed") return upload;
            } catch (recoveryError) {
                if (failures >= IMPORT_UPLOAD_RETRY_LIMIT) throw recoveryError;
            }
        }
    }
    return upload;
}

async function sealImportUpload(initial: ImportUpload, file: File): Promise<ImportUpload> {
    let upload = initial;
    let failures = 0;
    while (true) {
        try {
            return await readResult<ImportUpload>(await authorizedFetch(
                `/api/imports/uploads/${encodeURIComponent(upload.id)}/seal`,
                { method: "POST" }));
        } catch (error) {
            if (!isResumableUploadError(error) || failures >= IMPORT_UPLOAD_RETRY_LIMIT) throw error;
            failures++;
            await wait(250 * 2 ** (failures - 1));
            try {
                upload = await getImportUpload(upload.id);
                validateUpload(upload, file);
                if (upload.status === "Sealed") return upload;
                if (upload.uploadedSize < file.size) upload = await uploadInChunks(upload, file);
            } catch (recoveryError) {
                if (failures >= IMPORT_UPLOAD_RETRY_LIMIT) throw recoveryError;
            }
        }
    }
}

async function getImportUpload(id: string) {
    return readResult<ImportUpload>(await authorizedFetch(`/api/imports/uploads/${encodeURIComponent(id)}`));
}

async function findPendingUpload(
    fingerprint: string,
    resourceType: ImportResource,
    file: File,
): Promise<ImportUpload | null> {
    const pending = readPendingUploads()[fingerprint];
    if (!pending) return null;
    try {
        const upload = await getImportUpload(pending.id);
        if (upload.resourceType === resourceType && upload.fileName === file.name &&
            upload.fileSize === file.size && upload.uploadedSize >= 0 && upload.uploadedSize <= file.size)
            return upload;
    } catch (error) {
        if (!(error instanceof ApiError) || error.status !== 404) throw error;
    }
    forgetPendingUpload(fingerprint);
    return null;
}

function validateUpload(upload: ImportUpload, file: File) {
    if (upload.fileName !== file.name || upload.fileSize !== file.size ||
        upload.uploadedSize < 0 || upload.uploadedSize > file.size)
        throw new Error("The persisted upload does not match the selected file.");
}

function isResumableUploadError(error: unknown) {
    return !(error instanceof ApiError) || error.status === 409 || error.status >= 500;
}

function uploadFingerprint(resourceType: ImportResource, file: File) {
    return `${resourceType}:${file.name}:${file.size}:${file.lastModified}`;
}

function readPendingUploads(): Record<string, PendingImportUpload> {
    if (typeof window === "undefined") return {};
    try {
        const parsed = JSON.parse(localStorage.getItem(UPLOAD_STORAGE_KEY) ?? "{}") as unknown;
        if (!parsed || typeof parsed !== "object" || Array.isArray(parsed)) return {};
        const cutoff = Date.now() - MAX_PENDING_UPLOAD_AGE_MS;
        const uploads = Object.fromEntries(Object.entries(parsed).flatMap(([key, value]) => {
            if (!value || typeof value !== "object" || Array.isArray(value)) return [];
            const item = value as Record<string, unknown>;
            if (typeof item.id !== "string" || !/^[1-9]\d*$/.test(item.id) ||
                typeof item.createdAt !== "string") return [];
            const createdAt = Date.parse(item.createdAt);
            if (Number.isNaN(createdAt) || createdAt < cutoff) return [];
            return [[key, { id: item.id, createdAt: item.createdAt }]];
        }));
        if (Object.keys(uploads).length === 0) localStorage.removeItem(UPLOAD_STORAGE_KEY);
        else localStorage.setItem(UPLOAD_STORAGE_KEY, JSON.stringify(uploads));
        return uploads;
    } catch {
        localStorage.removeItem(UPLOAD_STORAGE_KEY);
        return {};
    }
}

function rememberPendingUpload(fingerprint: string, id: string) {
    if (typeof window === "undefined") return;
    const uploads = readPendingUploads();
    uploads[fingerprint] = { id, createdAt: new Date().toISOString() };
    localStorage.setItem(UPLOAD_STORAGE_KEY, JSON.stringify(uploads));
}

function forgetPendingUpload(fingerprint: string) {
    if (typeof window === "undefined") return;
    const uploads = readPendingUploads();
    delete uploads[fingerprint];
    if (Object.keys(uploads).length === 0) localStorage.removeItem(UPLOAD_STORAGE_KEY);
    else localStorage.setItem(UPLOAD_STORAGE_KEY, JSON.stringify(uploads));
}

function wait(milliseconds: number) {
    return new Promise(resolve => setTimeout(resolve, milliseconds));
}

export async function downloadImportTemplate(resourceType: ImportResource, format: ImportFormat) {
    const response = await authorizedFetch(
        `/api/imports/templates/${encodeURIComponent(resourceType)}?format=${encodeURIComponent(format)}`);
    if (!response.ok) await readResult(response);
    await saveDownload(response, `${resourceType}-import-template.${format}`);
}

export async function downloadImportErrors(jobId: string, resourceType: ImportResource) {
    const response = await authorizedFetch(`/api/imports/jobs/${encodeURIComponent(jobId)}/errors`);
    if (!response.ok) await readResult(response);
    await saveDownload(response, `${resourceType}-import-errors.csv`);
}

async function saveDownload(response: Response, fallback: string) {
    const blob = await response.blob();
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = exportFileName(response.headers.get("content-disposition"), fallback);
    document.body.appendChild(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(url), 60_000);
}

export function trackImportJob(job: ImportJob) {
    if (typeof window === "undefined") return;
    const tracked: TrackedImportJob = {
        id: String(job.id),
        resourceType: job.resourceType,
        format: job.format,
        createdAt: job.createdAt || new Date().toISOString(),
    };
    const jobs = readTrackedImportJobs().filter(item => item.id !== tracked.id);
    jobs.push(tracked);
    writeTrackedJobs(jobs);
    window.dispatchEvent(new CustomEvent(IMPORT_JOB_TRACKED_EVENT, { detail: { jobId: tracked.id } }));
}

export function readTrackedImportJobs(): TrackedImportJob[] {
    if (typeof window === "undefined") return [];
    try {
        const parsed = JSON.parse(localStorage.getItem(STORAGE_KEY) ?? "[]") as unknown;
        if (!Array.isArray(parsed)) return [];
        const cutoff = Date.now() - MAX_TRACKING_AGE_MS;
        const jobs = parsed.flatMap(value => {
            if (!value || typeof value !== "object") return [];
            const item = value as Record<string, unknown>;
            if (typeof item.id !== "string" || typeof item.resourceType !== "string" ||
                typeof item.format !== "string" || typeof item.createdAt !== "string") return [];
            if (!["roles", "users", "posts", "categories", "series", "tags"].includes(item.resourceType) ||
                !["csv", "xlsx"].includes(item.format)) return [];
            const createdAt = Date.parse(item.createdAt);
            if (!Number.isNaN(createdAt) && createdAt < cutoff) return [];
            return [{
                id: item.id,
                resourceType: item.resourceType as ImportResource,
                format: item.format as ImportFormat,
                createdAt: item.createdAt,
            }];
        });
        writeTrackedJobs(jobs);
        return jobs;
    } catch {
        localStorage.removeItem(STORAGE_KEY);
        return [];
    }
}

export function removeTrackedImportJob(id: string) {
    if (typeof window === "undefined") return;
    writeTrackedJobs(readTrackedImportJobs().filter(job => job.id !== id));
}

function writeTrackedJobs(jobs: TrackedImportJob[]) {
    if (jobs.length === 0) localStorage.removeItem(STORAGE_KEY);
    else localStorage.setItem(STORAGE_KEY, JSON.stringify(jobs));
}

export function importJobSocketUrl() {
    const url = new URL("/ws/imports", realtimeUrl("/"));
    url.protocol = url.protocol === "https:" ? "wss:" : "ws:";
    return url.toString();
}
