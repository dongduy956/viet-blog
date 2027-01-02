"use client";

import { privateApi } from "@/libs/api";

export const SYSTEM_NOTIFICATION_EVENT = "admin-system-notifications-changed";

export type SystemNotificationKind = "export" | "import";
export type SystemNotificationStatus = "pending" | "processing" | "success" | "warning" | "error";

export interface SystemNotificationItem {
  id: string;
  jobId: string;
  kind: SystemNotificationKind;
  status: SystemNotificationStatus;
  title: string;
  description: string;
  resourceType: string;
  format?: "csv" | "xlsx";
  fileName?: string;
  canDownload?: boolean;
  createdAt: string;
  updatedAt: string;
}

interface TransferJobRecord {
  id: string;
  jobType: "Export" | "Import";
  resourceType: string;
  format: string;
  status: "Pending" | "Processing" | "Completed" | "Failed";
  rowsWritten: number;
  fileName?: string;
  error?: string;
  resultJson?: string;
  createdAt: string;
  completedAt?: string;
}

interface TransferJobCatalog {
  jobs: TransferJobRecord[];
}

export function resourceLabel(resourceType: string, locale: "vi" | "en" = "vi") {
  const labelsVi: Record<string, string> = {
    roles: "vai trò",
    users: "người dùng",
    posts: "bài viết",
    comments: "bình luận",
    categories: "chuyên mục",
    series: "chuỗi bài viết",
    tags: "thẻ bài viết",
    short_links: "link rút gọn",
    "newsletter-subscriptions": "đăng ký email",
    "telegram-subscriptions": "đăng ký Telegram",
    broadcasts: "lịch sử gửi tin",
  };
  const labelsEn: Record<string, string> = {
    roles: "roles",
    users: "users",
    posts: "posts",
    comments: "comments",
    categories: "categories",
    series: "series",
    tags: "tags",
    short_links: "short links",
    "newsletter-subscriptions": "newsletter subscribers",
    "telegram-subscriptions": "Telegram subscribers",
    broadcasts: "broadcast history",
  };
  return (locale === "en" ? labelsEn : labelsVi)[resourceType] || (locale === "en" ? "data" : "dữ liệu");
}

function importResult(resultJson?: string) {
  try {
    const value = JSON.parse(resultJson || "{}") as Record<string, number>;
    return {
      created: Number(value.Created ?? value.created ?? 0),
      updated: Number(value.Updated ?? value.updated ?? 0),
      failed: Number(value.Failed ?? value.failed ?? 0),
    };
  } catch {
    return { created: 0, updated: 0, failed: 0 };
  }
}

function toNotification(job: TransferJobRecord, locale: "vi" | "en" = "vi"): SystemNotificationItem {
  const kind = job.jobType.toLowerCase() as SystemNotificationKind;
  const english = locale === "en";
  const label = resourceLabel(job.resourceType, locale);
  const result = importResult(job.resultJson);
  const isComplete = job.status === "Completed";
  const status: SystemNotificationStatus = job.status === "Pending" ? "pending"
    : job.status === "Processing" ? "processing"
      : job.status === "Failed" ? "error"
        : kind === "import" && result.failed > 0 ? "warning" : "success";

  let title = kind === "export"
    ? (english ? `Export queued for ${label}` : `Đang chờ xuất ${label}`)
    : (english ? `Import queued for ${label}` : `Đang chờ nhập ${label}`);
  let description = english ? "Waiting to start..." : "Tác vụ đang chờ xử lý.";
  if (job.status === "Processing") {
    title = kind === "export"
      ? (english ? `Preparing ${label} export` : `Đang tạo file xuất ${label}`)
      : (english ? `Importing ${label}` : `Đang nhập ${label}`);
    description = kind === "export"
      ? (english ? "Generating file..." : "File đang được tạo.")
      : (english ? `Processed ${job.rowsWritten || 0} rows.` : `Đã đọc ${job.rowsWritten || 0} dòng.`);
  } else if (isComplete && kind === "export") {
    title = english ? `Exported ${label}` : `Xuất ${label} thành công`;
    description = job.fileName || `${job.resourceType}.${job.format}`;
  } else if (isComplete) {
    title = result.failed > 0
      ? (english ? `Imported ${label} with errors` : `Đã nhập ${label}, có dòng lỗi`)
      : (english ? `Imported ${label}` : `Đã nhập ${label}`);
    description = english
      ? `Read ${job.rowsWritten || 0} rows; created ${result.created}, updated ${result.updated}, failed ${result.failed}.`
      : `Đã đọc ${job.rowsWritten || 0} dòng; tạo ${result.created}, cập nhật ${result.updated}, lỗi ${result.failed}.`;
  } else if (job.status === "Failed") {
    title = `${kind === "export" ? (english ? "Export" : "Xuất") : (english ? "Import" : "Nhập")} ${label} ${english ? "failed" : "thất bại"}`;
    description = job.error || (english ? "Unable to complete this task right now." : "Không thể hoàn tất tác vụ lúc này.");
  }

  return {
    id: `${kind}-${job.id}`,
    jobId: job.id,
    kind,
    status,
    title,
    description,
    resourceType: job.resourceType,
    format: job.format === "xlsx" ? "xlsx" : "csv",
    fileName: job.fileName,
    canDownload: isComplete && (kind === "export" || Boolean(job.fileName)),
    createdAt: job.createdAt,
    updatedAt: job.completedAt || job.createdAt,
  };
}

export async function getSystemNotifications(limit = 20, locale: "vi" | "en" = "vi") {
  const response = await privateApi.get<TransferJobCatalog>("/api/jobs/history", { params: { limit } });
  return (response.data.jobs || []).map((job) => toNotification(job, locale));
}

export function upsertSystemNotification(item: { status: SystemNotificationStatus } & Record<string, unknown>) {
  if (typeof window === "undefined") return;
  window.dispatchEvent(new CustomEvent(SYSTEM_NOTIFICATION_EVENT, { detail: { status: item.status } }));
}
