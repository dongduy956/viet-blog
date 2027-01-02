"use client";

import { useCallback, useEffect, useRef } from "react";
import { App, Button } from "antd";
import { LoadingOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { getApiErrorMessage, tokenStorage } from "@/libs/api";
import {
    EXPORT_JOB_TRACKED_EVENT,
    downloadExportJob,
    exportJobSocketUrl,
    readTrackedExportJobs,
    removeTrackedExportJob,
    type ExportFormat,
} from "@/services/exportJobs";
import { upsertSystemNotification } from "@/services/systemNotifications";

interface DownloadableExportJob {
    id: string;
    resourceType: string;
    format: ExportFormat;
    fileName?: string;
}

interface ExportJobSocketMessage {
    type?: string;
    jobId?: string;
    status?: string;
    resourceType?: string;
    format?: string;
    fileName?: string;
    error?: string;
}

function resourceLabel(resourceType: string, locale: "vi" | "en") {
    if (locale === "en") {
        if (resourceType === "roles") return "roles";
        if (resourceType === "users") return "users";
        if (resourceType === "posts") return "posts";
        if (resourceType === "comments") return "comments";
        if (resourceType === "categories") return "categories";
        if (resourceType === "series") return "series";
        if (resourceType === "tags") return "tags";
        if (resourceType === "short_links") return "short links";
        if (resourceType === "newsletter-subscriptions") return "newsletter subscribers";
        if (resourceType === "telegram-subscriptions") return "Telegram subscribers";
        if (resourceType === "broadcasts") return "broadcast history";
        return "data";
    }
    if (resourceType === "roles") return "vai trò";
    if (resourceType === "users") return "người dùng";
    if (resourceType === "posts") return "bài viết";
    if (resourceType === "comments") return "bình luận";
    if (resourceType === "categories") return "chuyên mục";
    if (resourceType === "series") return "chuỗi bài viết";
    if (resourceType === "tags") return "thẻ từ khóa";
    if (resourceType === "short_links") return "link rút gọn";
    if (resourceType === "newsletter-subscriptions") return "đăng ký email";
    if (resourceType === "telegram-subscriptions") return "đăng ký Telegram";
    if (resourceType === "broadcasts") return "lịch sử gửi tin";
    return "dữ liệu";
}

function fallbackFileName(job: Pick<DownloadableExportJob, "resourceType" | "format">) {
    return `${job.resourceType || "export"}.${job.format}`;
}

function notificationKey(jobId: string) {
    return `export-job-${jobId}`;
}

export function ExportJobTracker() {
    const { locale } = useLanguage();
    const english = locale === "en";
    const { notification } = App.useApp();
    const activeDownloads = useRef(new Set<string>());

    const showProgress = useCallback((
        job: DownloadableExportJob,
        stage: "Pending" | "Processing" | "Downloading",
    ) => {
        const label = resourceLabel(job.resourceType, locale);
        const content = stage === "Pending"
            ? {
                message: english ? `Preparing export for ${label}` : `Đang chờ xuất ${label}`,
                description: english ? "Your export request has been received." : "Yêu cầu xuất dữ liệu đã được ghi nhận và đang chờ xử lý.",
            }
            : stage === "Processing"
                ? {
                    message: english ? `Creating ${label} export file` : `Đang tạo file xuất ${label}`,
                    description: english
                        ? "Preparing your file. You can keep working or switch pages."
                        : "File đang được tạo. Bạn có thể tiếp tục làm việc hoặc chuyển trang.",
                }
                : {
                    message: english ? `Downloading ${label} file` : `Đang tải file xuất ${label}`,
                    description: english
                        ? `Downloading ${job.fileName || fallbackFileName(job)} to your device.`
                        : `${job.fileName || fallbackFileName(job)} đang được tải xuống thiết bị.`,
                };

        upsertSystemNotification({
            jobId: job.id, kind: "export", status: stage === "Pending" ? "pending" : "processing",
            title: content.message, description: content.description, resourceType: job.resourceType,
            format: job.format, fileName: job.fileName,
        });

        notification.open({
            key: notificationKey(job.id),
            icon: <LoadingOutlined spin style={{ color: "var(--primary-ink)" }} />,
            title: content.message,
            description: content.description,
            placement: "bottomRight",
            duration: 0,
        });
    }, [english, locale, notification]);

    const downloadAgain = useCallback(async (job: DownloadableExportJob) => {
        showProgress(job, "Downloading");
        try {
            await downloadExportJob(job.id, job.resourceType);
            removeTrackedExportJob(job.id);
            notification.success({
                key: notificationKey(job.id),
                title: english
                    ? `Downloaded ${resourceLabel(job.resourceType, locale)}`
                    : `Đã tải file xuất ${resourceLabel(job.resourceType, locale)}`,
                description: job.fileName || fallbackFileName(job),
                placement: "bottomRight",
            });
        } catch (error) {
            notification.error({
                key: notificationKey(job.id),
                title: english
                    ? `Unable to download ${resourceLabel(job.resourceType, locale)}`
                    : `Không thể tải file xuất ${resourceLabel(job.resourceType, locale)}`,
                description: getApiErrorMessage(error, english ? "Please try downloading again." : "Vui lòng thử tải lại."),
                placement: "bottomRight",
                duration: 0,
            });
        }
    }, [english, locale, notification, showProgress]);

    const handleSocketMessage = useCallback(async (message: ExportJobSocketMessage) => {
        if (!message.jobId) return;
        if (message.type === "export-job-missing") {
            removeTrackedExportJob(message.jobId);
            notification.destroy(notificationKey(message.jobId));
            return;
        }
        if (message.type !== "export-job-changed") return;

        const trackedJob = readTrackedExportJobs().find((job) => job.id === message.jobId);
        if (!trackedJob) return;
        const job: DownloadableExportJob = {
            id: trackedJob.id,
            resourceType: message.resourceType || trackedJob.resourceType,
            format: message.format === "xlsx" || message.format === "csv"
                ? message.format
                : trackedJob.format,
            fileName: message.fileName || undefined,
        };

        if (message.status === "Completed") {
            if (activeDownloads.current.has(job.id)) return;
            activeDownloads.current.add(job.id);
            showProgress(job, "Downloading");
            try {
                await downloadExportJob(job.id, job.resourceType);
                removeTrackedExportJob(job.id);
                const label = resourceLabel(job.resourceType, locale);
                upsertSystemNotification({
                    jobId: job.id, kind: "export", status: "success",
                    title: english ? `Exported ${label}` : `Xuất ${label} thành công`,
                    description: job.fileName || fallbackFileName(job), resourceType: job.resourceType, format: job.format, fileName: job.fileName, canDownload: true,
                });
                notification.success({
                    key: notificationKey(job.id),
                    title: english ? `Exported ${label}` : `Xuất ${label} thành công`,
                    description: english
                        ? `${job.fileName || fallbackFileName(job)} downloaded automatically.`
                        : `${job.fileName || fallbackFileName(job)} đã được tự động tải xuống.`,
                    placement: "bottomRight",
                    duration: 8,
                    btn: <Button size="small" onClick={() => void downloadAgain(job)}>{english ? "Download again" : "Tải lại"}</Button>,
                });
            } catch (error) {
                const label = resourceLabel(job.resourceType, locale);
                upsertSystemNotification({
                    jobId: job.id, kind: "export", status: "warning",
                    title: english ? `${label} export is ready` : `File xuất ${label} đã sẵn sàng`,
                    description: getApiErrorMessage(error, english ? "Browser could not download automatically." : "Trình duyệt chưa thể tự tải file."), resourceType: job.resourceType, format: job.format, fileName: job.fileName, canDownload: true,
                });
                notification.warning({
                    key: notificationKey(job.id),
                    title: english ? `${label} export is ready` : `File xuất ${label} đã sẵn sàng`,
                    description: getApiErrorMessage(error, english ? "Browser could not download automatically." : "Trình duyệt chưa thể tự tải file."),
                    placement: "bottomRight",
                    duration: 0,
                    btn: <Button size="small" type="primary" onClick={() => void downloadAgain(job)}>{english ? "Download file" : "Tải file"}</Button>,
                });
            } finally {
                activeDownloads.current.delete(job.id);
            }
        } else if (message.status === "Processing") {
            showProgress(job, "Processing");
        } else if (message.status === "Pending") {
            showProgress(job, "Pending");
        } else if (message.status === "Failed") {
            removeTrackedExportJob(job.id);
            const label = resourceLabel(job.resourceType, locale);
            const errDesc = message.error || (english ? "Unable to complete export right now." : "Không thể hoàn tất xuất dữ liệu lúc này.");
            upsertSystemNotification({
                jobId: job.id, kind: "export", status: "error",
                title: english ? `Export ${label} failed` : `Xuất ${label} thất bại`,
                description: errDesc, resourceType: job.resourceType, format: job.format,
            });
            notification.error({
                key: notificationKey(job.id),
                title: english ? `Export ${label} failed` : `Xuất ${label} thất bại`,
                description: errDesc,
                placement: "bottomRight",
                duration: 0,
            });
        }
    }, [downloadAgain, english, locale, notification, showProgress]);

    useEffect(() => {
        let stopped = false;
        let socket: WebSocket | null = null;
        let socketReady = false;
        let reconnectTimer: number | undefined;
        let reconnectDelay = 1_000;

        const showTrackedJobs = (requestedJobIds?: string[]) => {
            const requestedIds = requestedJobIds ? new Set(requestedJobIds) : null;
            readTrackedExportJobs()
                .filter((job) => !requestedIds || requestedIds.has(job.id))
                .forEach((job) => showProgress(job, "Pending"));
        };

        const sendWatch = (requestedJobIds?: string[]) => {
            if (!socketReady || socket?.readyState !== WebSocket.OPEN) return;
            const requestedIds = requestedJobIds ? new Set(requestedJobIds) : null;
            const jobIds = readTrackedExportJobs()
                .filter((job) => !requestedIds || requestedIds.has(job.id))
                .map((job) => job.id);
            if (jobIds.length > 0) socket.send(JSON.stringify({ type: "watch", jobIds }));
        };

        const connect = () => {
            const accessToken = tokenStorage.getAccessToken();
            if (stopped || !accessToken || socket?.readyState === WebSocket.CONNECTING ||
                socket?.readyState === WebSocket.OPEN) return;

            socketReady = false;
            const currentSocket = new WebSocket(exportJobSocketUrl());
            socket = currentSocket;
            currentSocket.onopen = () => {
                reconnectDelay = 1_000;
                currentSocket.send(JSON.stringify({ type: "authenticate", accessToken }));
            };
            currentSocket.onmessage = (event) => {
                try {
                    const message = JSON.parse(String(event.data)) as ExportJobSocketMessage;
                    if (message.type === "ready") {
                        socketReady = true;
                        sendWatch();
                    } else {
                        void handleSocketMessage(message);
                    }
                } catch {
                    // Ignore malformed messages and keep the socket connected.
                }
            };
            currentSocket.onerror = () => currentSocket.close();
            currentSocket.onclose = () => {
                if (socket === currentSocket) socket = null;
                socketReady = false;
                if (stopped) return;
                reconnectTimer = window.setTimeout(connect, reconnectDelay);
                reconnectDelay = Math.min(reconnectDelay * 2, 30_000);
            };
        };

        const handleTrackedJob = (event: Event) => {
            const jobId = (event as CustomEvent<{ jobId?: string }>).detail?.jobId;
            showTrackedJobs(jobId ? [jobId] : undefined);
            sendWatch(jobId ? [jobId] : undefined);
        };
        const handleStorage = (event: StorageEvent) => {
            if (event.storageArea === localStorage) {
                showTrackedJobs();
                sendWatch();
            }
        };
        const handleOnline = () => {
            if (socketReady) sendWatch();
            else {
                if (reconnectTimer !== undefined) window.clearTimeout(reconnectTimer);
                reconnectTimer = undefined;
                connect();
            }
        };

        window.addEventListener(EXPORT_JOB_TRACKED_EVENT, handleTrackedJob);
        window.addEventListener("storage", handleStorage);
        window.addEventListener("online", handleOnline);
        showTrackedJobs();
        connect();

        return () => {
            stopped = true;
            window.removeEventListener(EXPORT_JOB_TRACKED_EVENT, handleTrackedJob);
            window.removeEventListener("storage", handleStorage);
            window.removeEventListener("online", handleOnline);
            if (reconnectTimer !== undefined) window.clearTimeout(reconnectTimer);
            socket?.close();
        };
    }, [handleSocketMessage, showProgress]);

    return null;
}
