"use client";

import { useCallback, useEffect, useRef, type CSSProperties } from "react";
import { useSWRConfig } from "swr";
import { App, Button } from "antd";
import { LoadingOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { getApiErrorMessage, tokenStorage } from "@/libs/api";
import {
    IMPORT_JOB_TRACKED_EVENT,
    downloadImportErrors,
    importJobSocketUrl,
    readTrackedImportJobs,
    removeTrackedImportJob,
    type ImportResource,
} from "@/services/importJobs";
import { upsertSystemNotification } from "@/services/systemNotifications";

interface ImportSocketMessage {
    type?: string;
    jobId?: string;
    status?: string;
    resourceType?: ImportResource;
    format?: string;
    progress?: number;
    created?: number;
    updated?: number;
    skipped?: number;
    failed?: number;
    errorFileName?: string;
    error?: string;
}

const notificationStyle: CSSProperties = {
    width: "min(384px, calc(100vw - 32px))",
    maxWidth: "calc(100vw - 32px)",
    marginInlineStart: 0,
};

function notificationKey(jobId: string) {
    return `import-job-${jobId}`;
}

function resourceLabel(resourceType: string, locale: "vi" | "en") {
    if (locale === "en") {
        if (resourceType === "roles") return "roles";
        if (resourceType === "users") return "users";
        if (resourceType === "posts") return "posts";
        if (resourceType === "categories") return "categories";
        if (resourceType === "series") return "series";
        if (resourceType === "tags") return "tags";
        return "data";
    }
    if (resourceType === "roles") return "vai trò";
    if (resourceType === "users") return "người dùng";
    if (resourceType === "posts") return "bài viết";
    if (resourceType === "categories") return "chuyên mục";
    if (resourceType === "series") return "chuỗi bài viết";
    if (resourceType === "tags") return "thẻ từ khóa";
    return "dữ liệu";
}

export function ImportJobTracker() {
    const { locale } = useLanguage();
    const english = locale === "en";
    const { notification, message } = App.useApp();
    const { mutate } = useSWRConfig();
    const socketRef = useRef<WebSocket | null>(null);
    const retryRef = useRef<ReturnType<typeof setTimeout> | null>(null);
    const attemptsRef = useRef(0);
    const closedRef = useRef(false);

    const watch = useCallback((socket: WebSocket) => {
        const jobs = readTrackedImportJobs();
        if (jobs.length === 0) return;
        socket.send(JSON.stringify({ type: "watch", jobIds: jobs.map(job => job.id) }));
    }, []);

    const downloadErrors = useCallback(async (jobId: string, resourceType: ImportResource) => {
        try {
            await downloadImportErrors(jobId, resourceType);
        } catch (error) {
            message.error(getApiErrorMessage(error, english ? "Unable to download error report." : "Không thể tải báo cáo lỗi."));
        }
    }, [english, message]);

    const refreshImportedResource = useCallback((resourceType: ImportResource) => {
        const prefixes: Record<ImportResource, string> = {
            roles: "/api/roles",
            users: "/api/auth/users",
            posts: "/api/admin/posts",
            categories: "/api/posts/categories",
            series: "/api/posts/series",
            tags: "/api/posts/tags",
        };
        const prefix = prefixes[resourceType];
        void mutate(
            key => typeof key === "string" && (key === prefix || key.startsWith(`${prefix}?`)),
            undefined,
            { revalidate: true },
        );
    }, [mutate]);
    const handle = useCallback((payload: ImportSocketMessage) => {
        if (payload.type === "ready") {
            if (socketRef.current?.readyState === WebSocket.OPEN) watch(socketRef.current);
            return;
        }
        if (!payload.jobId) return;
        if (payload.type === "import-job-missing") {
            removeTrackedImportJob(payload.jobId);
            notification.destroy(notificationKey(payload.jobId));
            return;
        }
        if (payload.type !== "import-job-changed" || !payload.resourceType) return;

        const label = resourceLabel(payload.resourceType, locale);
        const key = notificationKey(payload.jobId);
        const progress = Number(payload.progress || 0).toLocaleString(english ? "en-US" : "vi-VN");
        const failed = Number(payload.failed || 0);
        if (payload.status === "Pending" || payload.status === "Processing") {
            const title = payload.status === "Pending"
                ? (english ? `Import queued for ${label}` : `Đang chờ nhập ${label}`)
                : (english ? `Importing ${label}` : `Đang nhập ${label}`);
            const description = payload.status === "Pending"
                ? (english ? "Waiting for background processing to start." : "Đang chờ hệ thống bắt đầu xử lý.")
                : (english
                    ? `Processed ${progress} rows; ${failed.toLocaleString("en-US")} errors.`
                    : `Đã đọc ${progress} dòng; lỗi ${failed.toLocaleString("vi-VN")} dòng.`);
            upsertSystemNotification({ jobId: payload.jobId, kind: "import", status: payload.status === "Pending" ? "pending" : "processing", title, description, resourceType: payload.resourceType });
            notification.open({
                key,
                duration: 0,
                style: notificationStyle,
                icon: <LoadingOutlined spin />,
                title,
                description,
            });
            return;
        }

        const canDownload = Boolean(payload.errorFileName) && failed > 0;
        const download = canDownload ? (
            <Button size="small" onClick={() => void downloadErrors(payload.jobId!, payload.resourceType!)}>
                {english ? "Download error report" : "Tải báo cáo lỗi"}
            </Button>
        ) : undefined;
        if (payload.status === "Completed") {
            const title = failed > 0
                ? (english ? `Imported ${label} with errors` : `Đã nhập ${label}, có dòng lỗi`)
                : (english ? `Imported ${label}` : `Đã nhập ${label}`);
            const description = english
                ? `Read ${progress} rows; created ${payload.created || 0}, updated ${payload.updated || 0}, errors ${failed}.`
                : `Đã đọc ${progress} dòng; tạo ${payload.created || 0}, cập nhật ${payload.updated || 0}, lỗi ${failed}.`;
            upsertSystemNotification({
                jobId: payload.jobId, kind: "import", status: failed > 0 ? "warning" : "success",
                title, description, resourceType: payload.resourceType, fileName: payload.errorFileName, canDownload,
            });
            notification.success({
                key,
                duration: canDownload ? 0 : 8,
                style: notificationStyle,
                title,
                description,
                btn: download,
            });
            refreshImportedResource(payload.resourceType);
            removeTrackedImportJob(payload.jobId);
            return;
        }
        if (payload.status === "Failed") {
            const title = english ? `Import ${label} failed` : `Nhập ${label} thất bại`;
            const description = payload.error || (english ? `Stopped after ${progress} rows.` : `Quá trình nhập dừng sau ${progress} dòng.`);
            upsertSystemNotification({
                jobId: payload.jobId, kind: "import", status: "error", title,
                description, resourceType: payload.resourceType, fileName: payload.errorFileName, canDownload,
            });
            notification.error({
                key,
                duration: 0,
                style: notificationStyle,
                title,
                description,
                btn: download,
            });
            removeTrackedImportJob(payload.jobId);
        }
    }, [downloadErrors, english, locale, notification, refreshImportedResource, watch]);

    useEffect(() => {
        closedRef.current = false;
        const connect = () => {
            if (closedRef.current || !tokenStorage.getAccessToken()) return;
            const socket = new WebSocket(importJobSocketUrl());
            socketRef.current = socket;
            socket.onopen = () => {
                attemptsRef.current = 0;
                socket.send(JSON.stringify({
                    type: "authenticate",
                    accessToken: tokenStorage.getAccessToken(),
                }));
            };
            socket.onmessage = event => {
                try { handle(JSON.parse(event.data) as ImportSocketMessage); } catch { }
            };
            socket.onclose = () => {
                if (closedRef.current) return;
                const delay = Math.min(30_000, 1000 * 2 ** attemptsRef.current++);
                retryRef.current = setTimeout(connect, delay);
            };
        };
        connect();

        const tracked = () => {
            if (socketRef.current?.readyState === WebSocket.OPEN) watch(socketRef.current);
            else if (!socketRef.current || socketRef.current.readyState === WebSocket.CLOSED) connect();
        };
        window.addEventListener(IMPORT_JOB_TRACKED_EVENT, tracked);
        return () => {
            closedRef.current = true;
            window.removeEventListener(IMPORT_JOB_TRACKED_EVENT, tracked);
            if (retryRef.current) clearTimeout(retryRef.current);
            socketRef.current?.close();
            socketRef.current = null;
        };
    }, [handle, watch]);

    return null;
}
