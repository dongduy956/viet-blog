"use client";

import type { ReactNode } from "react";
import Link from "next/link";
import { Button } from "antd";
import {
  BarChartOutlined, FileTextOutlined, MailOutlined, PlusOutlined,
  ReloadOutlined, SendOutlined,
} from "@ant-design/icons";
import { AdminPageHeader, AdminStatusBadge, type AdminStatusTone } from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import type { BroadcastJobStatus, BroadcastRecord } from "@/services/broadcastService";
import styles from "./campaign.module.css";

export const composeHref = "/admin/newsletter-subscriptions/broadcast";

export function campaignStatus(english: boolean) {
  return {
    Pending: { tone: "neutral", label: english ? "Pending" : "Chờ gửi" },
    Processing: { tone: "info", label: english ? "Sending" : "Đang gửi" },
    Completed: { tone: "success", label: english ? "Completed" : "Hoàn tất" },
    Failed: { tone: "danger", label: english ? "Failed" : "Thất bại" },
    Cancelled: { tone: "neutral", label: english ? "Cancelled" : "Đã hủy" },
  } satisfies Record<BroadcastJobStatus, { tone: AdminStatusTone; label: string }>;
}

export function campaignTitle(job: BroadcastRecord, english: boolean) {
  const channel = job.channel === "telegram" ? "Telegram" : job.channel.toUpperCase();
  return job.subject.trim() || (english ? `${channel} message` : `Tin nhắn ${channel}`);
}

export function CampaignIdentity({ job }: { job: BroadcastRecord }) {
  const { locale } = useLanguage();
  const telegram = job.channel === "telegram";
  const title = campaignTitle(job, locale === "en");
  return (
    <div className={styles.identity}>
      <span className={styles.icon} data-tone={telegram ? "blue" : "green"}>
        {telegram ? <SendOutlined /> : <MailOutlined />}
      </span>
      <div className="min-w-0">
        <Link href={`/admin/broadcasts/${job.id}`} title={title}>{title}</Link>
        <div className={styles.byline}>
          <span>#{job.id}</span>
          <span>{telegram ? "Telegram" : job.channel === "email" ? "Email" : job.channel.toUpperCase()}</span>
          <span>{job.requestedByName || `Admin #${job.requestedBy}`}</span>
        </div>
      </div>
    </div>
  );
}

export function NewCampaignLink() {
  const { locale } = useLanguage();
  return (
    <Link href={composeHref} className={styles.create}>
      <PlusOutlined /> <span>{locale === "en" ? "New campaign" : "Tạo chiến dịch"}</span>
    </Link>
  );
}

export function CampaignHeader({
  id, job, tracking = false, canCreate, busy, refresh,
}: {
  id: string;
  job?: BroadcastRecord;
  tracking?: boolean;
  canCreate: boolean;
  busy: boolean;
  refresh: () => void;
}) {
  const { locale, dict } = useLanguage();
  const english = locale === "en";
  const status = job && campaignStatus(english)[job.status];
  const href = `/admin/broadcasts/${id}`;
  const t = dict.broadcastTracking;
  return (
    <div className={styles.header}>
      <AdminPageHeader
        backHref="/admin/broadcasts"
        backLabel={english ? "Broadcast history" : "Lịch sử gửi tin"}
        title={job ? campaignTitle(job, english) : `${t.title} #${id}`}
        actions={
          <>
            <Button icon={<ReloadOutlined />} aria-label={t.refresh} loading={busy} onClick={refresh}>
              {t.refresh}
            </Button>
            {canCreate && <NewCampaignLink />}
          </>
        }
      />
      {job && (
        <div className={styles.meta}>
          <span>#{id}</span>
          <AdminStatusBadge tone={job.channel === "telegram" ? "info" : "success"} label={job.channel.toUpperCase()} />
          {status && <AdminStatusBadge {...status} />}
          {tracking ? t.updated : (job.status === "Processing" || job.status === "Pending") &&
            (english ? "Live updates" : "Cập nhật trực tiếp")}
        </div>
      )}
      <nav className={styles.nav} aria-label={english ? "Campaign" : "Chiến dịch"}>
        <Link href={href} aria-current={!tracking ? "page" : undefined}>
          <FileTextOutlined /> {english ? "Overview" : "Tổng quan"}
        </Link>
        <Link href={href + "/tracking"} aria-current={tracking ? "page" : undefined}>
          <BarChartOutlined /> {english ? "Engagement" : "Hiệu quả"}
        </Link>
      </nav>
    </div>
  );
}

interface Metric {
  label: string;
  icon: ReactNode;
  value: number | string;
  tone?: "green" | "blue" | "amber" | "red";
  detail?: ReactNode;
  percent?: number;
}

export function CampaignMetrics({ items, loading }: { items: Metric[]; loading?: boolean }) {
  const { locale } = useLanguage();
  return (
    <dl className={styles.metrics} aria-busy={loading}>
      {items.map(({ label, icon, value, tone = "green", detail, percent }) => (
        <div key={label} data-tone={tone}>
          <dt><span className={styles.icon}>{icon}</span>{label}</dt>
          <dd>
            <strong>{loading ? "—" : value.toLocaleString(locale)}</strong>
            {percent != null && !loading && <ProgressLine percent={percent} />}
            {detail && !loading && <div className={styles.detail}>{detail}</div>}
          </dd>
        </div>
      ))}
    </dl>
  );
}

export function processedPercent(job: BroadcastRecord) {
  return job.recipientCount ? Math.min(100, Math.round(100 * job.rowsWritten / job.recipientCount)) : 0;
}

function ProgressLine({ percent }: { percent: number }) {
  return (
    <div className={styles.track} aria-hidden="true">
      <div style={{ width: Math.min(100, Math.max(percent, 0)) + "%" }} />
    </div>
  );
}

export function DeliveryProgress({ job }: { job: BroadcastRecord }) {
  const { locale } = useLanguage();
  const english = locale === "en";
  const percent = processedPercent(job);
  return (
    <div className={styles.progress} data-tone={job.status === "Failed" ? "red" : "green"}>
      <div className="flex justify-between gap-2">
        <span>{job.rowsWritten.toLocaleString(locale)} / {job.recipientCount.toLocaleString(locale)}</span>
        <b>{percent}%</b>
      </div>
      <ProgressLine percent={percent} />
      {job.succeeded.toLocaleString(locale)} {english ? "accepted" : "đã tiếp nhận"}
      {job.failed > 0 && <strong data-tone="red"> · {job.failed} {english ? "failed" : "lỗi"}</strong>}
    </div>
  );
}
