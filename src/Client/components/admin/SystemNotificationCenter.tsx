"use client";

import { useCallback, useEffect, useState } from "react";
import { BellOutlined, CheckCircleFilled, CloseCircleFilled, DownloadOutlined, FileExcelOutlined, InboxOutlined, LoadingOutlined, WarningFilled } from "@ant-design/icons";
import { App, Button, Popover } from "antd";
import { getApiErrorMessage } from "@/libs/api";
import { downloadExportJob } from "@/services/exportJobs";
import { downloadImportErrors, type ImportResource } from "@/services/importJobs";
import {
  getSystemNotifications,
  SYSTEM_NOTIFICATION_EVENT,
  type SystemNotificationItem,
} from "@/services/systemNotifications";

interface Props {
  locale: "vi" | "en";
  title: string;
}

export function SystemNotificationCenter({ locale, title }: Props) {
  const { message } = App.useApp();
  const [items, setItems] = useState<SystemNotificationItem[]>([]);
  const [unread, setUnread] = useState(0);
  const [open, setOpen] = useState(false);
  const [downloading, setDownloading] = useState<string>();
  const [pulse, setPulse] = useState(false);
  const text = useCallback((vi: string, en: string) => locale === "vi" ? vi : en, [locale]);
  const refresh = useCallback(async () => {
    try { setItems(await getSystemNotifications(20, locale)); } catch { return; }
  }, [locale]);

  useEffect(() => {
    const initialRefresh = window.setTimeout(() => void refresh(), 0);
    const changed = (event: Event) => {
      void refresh();
      const status = (event as CustomEvent<{ status?: string }>).detail?.status;
      if (status === "success" || status === "warning" || status === "error") {
        setUnread((value) => Math.min(value + 1, 99));
        setPulse(false);
        requestAnimationFrame(() => setPulse(true));
        window.setTimeout(() => setPulse(false), 1200);
      }
    };
    window.addEventListener(SYSTEM_NOTIFICATION_EVENT, changed);
    return () => {
      window.clearTimeout(initialRefresh);
      window.removeEventListener(SYSTEM_NOTIFICATION_EVENT, changed);
    };
  }, [refresh]);
  const onOpenChange = (next: boolean) => {
    setOpen(next);
    if (next) setUnread(0);
  };

  const download = async (item: SystemNotificationItem) => {
    setDownloading(item.id);
    try {
      if (item.kind === "export") await downloadExportJob(item.jobId, item.resourceType);
      else await downloadImportErrors(item.jobId, item.resourceType as ImportResource);
      message.success(text("Đã bắt đầu tải file.", "File download started."));
    } catch (error) {
      message.error(getApiErrorMessage(error, text("Không thể tải file.", "Unable to download file.")));
    } finally {
      setDownloading(undefined);
    }
  };

  const statusIcon = (item: SystemNotificationItem) => {
    if (item.status === "pending" || item.status === "processing") return <LoadingOutlined spin />;
    if (item.status === "success") return <CheckCircleFilled />;
    if (item.status === "warning") return <WarningFilled />;
    return <CloseCircleFilled />;
  };

  const content = (
    <div className="system-notification-panel">
      <div className="system-notification-toolbar">
        <span>{text(`${items.length} hoạt động gần đây`, `${items.length} recent activities`)}</span>
      </div>
      <div className="system-notification-list">
        {items.length === 0 ? (
          <div className="system-notification-empty">
            <span className="system-notification-empty-icon"><InboxOutlined /></span>
            <strong>{text("Chưa có thông báo mới", "No new notifications")}</strong>
            <span>{text("Kết quả nhập và xuất dữ liệu sẽ xuất hiện tại đây.", "Import and export updates will appear here.")}</span>
          </div>
        ) : items.map((item) => (
          <article key={item.id} className={`system-notification-item is-${item.status}`}>
            <span className="system-notification-status">{statusIcon(item)}</span>
            <div className="system-notification-copy">
              <strong>{item.title}</strong>
              <p>{item.description}</p>
              <time>{new Intl.DateTimeFormat(locale === "vi" ? "vi-VN" : "en-US", { hour: "2-digit", minute: "2-digit", day: "2-digit", month: "2-digit" }).format(new Date(item.updatedAt))}</time>
            </div>
            {item.canDownload && (
              <Button className="system-notification-download" size="small" type="primary" icon={downloading === item.id ? <LoadingOutlined spin /> : item.kind === "export" ? <FileExcelOutlined /> : <DownloadOutlined />} disabled={downloading === item.id} onClick={() => void download(item)}>
                {text(item.kind === "export" ? "Tải lại" : "Tải lỗi", item.kind === "export" ? "Download" : "Errors")}
              </Button>
            )}
          </article>
        ))}
      </div>
    </div>
  );

  return (
    <Popover open={open} onOpenChange={onOpenChange} trigger="click" placement="bottomRight" title={title} content={content} overlayClassName="system-notification-popover">
      <button type="button" className={`system-notification-bell relative flex items-center justify-center w-9 h-9 rounded-lg text-[var(--text-secondary)] hover:text-[#235c52] dark:hover:text-[#34d399] hover:bg-[var(--surface-muted)] transition-colors border border-[var(--border-subtle)] bg-[var(--surface-card)] cursor-pointer flex-shrink-0 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] ${pulse ? "is-pulsing" : ""}`} title={title} aria-label={title}>
        <BellOutlined className="text-base" />
        {unread > 0 && <span className="system-notification-badge tabular-nums">{unread > 9 ? "9+" : unread}</span>}
      </button>
    </Popover>
  );
}
