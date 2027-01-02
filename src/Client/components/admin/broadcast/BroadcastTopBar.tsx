"use client";

import Link from "next/link";
import {
  ArrowLeftOutlined,
  ClockCircleOutlined,
  HistoryOutlined,
  MailOutlined,
  SendOutlined,
  ThunderboltOutlined,
} from "@ant-design/icons";
import { Button, DatePicker, Segmented } from "antd";
import type { Dayjs } from "dayjs";
import {
  AdminStatusBadge,
  type AdminStatusTone,
} from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import type {
  BroadcastChannel,
  BroadcastJobStatus,
} from "@/services/broadcastService";

interface BroadcastTopBarProps {
  channel: BroadcastChannel;
  scheduleMode: "immediate" | "scheduled";
  scheduledAt?: Dayjs;
  scheduleError?: string;
  recipientCount: number;
  submitting: boolean;
  locked: boolean;
  canViewHistory: boolean;
  backHref?: string;
  jobStatus?: BroadcastJobStatus;
  onChannelChange: (next: BroadcastChannel) => void;
  onScheduleModeChange: (mode: "immediate" | "scheduled") => void;
  onScheduledAtChange: (value: Dayjs | undefined) => void;
  onSubmitClick: () => void;
}

export function BroadcastTopBar({
  channel,
  scheduleMode,
  scheduledAt,
  scheduleError,
  recipientCount,
  submitting,
  locked,
  canViewHistory,
  backHref,
  jobStatus,
  onChannelChange,
  onScheduleModeChange,
  onScheduledAtChange,
  onSubmitClick,
}: BroadcastTopBarProps) {
  const { dict, locale } = useLanguage();
  const english = locale === "en";
  const t = dict.broadcastCompose;

  const statusPill = jobStatus ? (
    (() => {
      const meta: Record<
        BroadcastJobStatus,
        { tone: AdminStatusTone; label: string }
      > = {
        Pending: { tone: "neutral", label: t.monitorStatusPending },
        Processing: { tone: "info", label: t.monitorStatusProcessing },
        Completed: { tone: "success", label: t.monitorStatusCompleted },
        Failed: { tone: "danger", label: t.monitorStatusFailed },
        Cancelled: { tone: "neutral", label: t.monitorStatusCancelled },
      };
      const current = meta[jobStatus];
      return <AdminStatusBadge tone={current.tone} label={current.label} />;
    })()
  ) : scheduleMode === "scheduled" ? (
    <AdminStatusBadge tone="info" label={t.scheduledBadge} />
  ) : (
    <AdminStatusBadge tone="success" label={t.draftBadge} />
  );

  const primaryActionText =
    scheduleMode === "scheduled" ? t.submitSchedule : t.submitSendNow;
  const primaryLabel =
    recipientCount > 0
      ? `${primaryActionText} (${recipientCount})`
      : primaryActionText;

  return (
    <header className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div className="min-w-0 grow basis-72">
          <div className="flex items-center gap-3">
            <h1 className="m-0 text-2xl font-bold tracking-tight text-foreground sm:text-[28px]">
              {t.title}
            </h1>
            {statusPill}
          </div>
          <p className="mt-1 text-sm leading-relaxed text-text-secondary">{t.subtitle}</p>
        </div>
        <div className="admin-actions flex flex-wrap items-center gap-2 max-sm:w-full">
          {backHref && (
            <Link href={backHref} className="inline-flex items-center justify-center gap-2 rounded-lg border border-(--border-subtle) bg-(--surface-card) px-3 text-text-secondary hover:text-primary-ink">
              <ArrowLeftOutlined />
              {english ? "Subscribers" : "Người đăng ký"}
            </Link>
          )}
          {canViewHistory && (
            <Link href="/admin/broadcasts" className="inline-flex items-center justify-center gap-2 rounded-lg border border-(--border-subtle) bg-(--surface-card) px-3 text-text-secondary hover:text-primary-ink">
              <HistoryOutlined /> {t.historyLink}
            </Link>
          )}
          <Button
            type="primary"
            icon={scheduleMode === "scheduled" ? <ClockCircleOutlined /> : <SendOutlined />}
            loading={submitting}
            disabled={locked || submitting}
            onClick={onSubmitClick}
            data-testid="broadcast-submit-button"
            className="tabular-nums max-sm:w-full"
          >
            {primaryLabel}
          </Button>
        </div>
      </div>

      <div className="flex flex-wrap gap-x-6 gap-y-3 rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-4">
        <div className="flex min-w-0 flex-1 basis-60 flex-col gap-2">
          <span id="campaign-channel" className="text-[13px] font-semibold">{english ? "Channel" : "Kênh gửi"}</span>
          <Segmented<BroadcastChannel>
            aria-labelledby="campaign-channel"
            block
            value={channel}
            disabled={locked}
            onChange={onChannelChange}
            options={[
              { value: "email", icon: <MailOutlined />, label: t.channelEmail },
              { value: "telegram", icon: <SendOutlined />, label: t.channelTelegram },
            ]}
          />
        </div>
        <div className="flex min-w-0 flex-1 basis-60 flex-col gap-2">
          <span id="campaign-schedule" className="text-[13px] font-semibold">{english ? "Delivery" : "Thời điểm gửi"}</span>
          <Segmented<"immediate" | "scheduled">
            aria-labelledby="campaign-schedule"
            block
            value={scheduleMode}
            disabled={locked}
            onChange={onScheduleModeChange}
            options={[
              { value: "immediate", icon: <ThunderboltOutlined />, label: t.scheduleImmediate },
              { value: "scheduled", icon: <ClockCircleOutlined />, label: t.scheduleLater },
            ]}
          />
        </div>
        {scheduleMode === "scheduled" && (
          <div className="flex min-w-0 flex-1 basis-60 flex-col gap-2">
            <label htmlFor="campaign-datetime" className="text-[13px] font-semibold">
              {english ? "Date and time" : "Ngày và giờ gửi"}
            </label>
            <DatePicker
              id="campaign-datetime"
              value={scheduledAt}
              disabled={locked}
              showTime={{ format: "HH:mm" }}
              format="DD/MM/YYYY HH:mm"
              placeholder={t.schedulePlaceholder}
              disabledDate={(current) =>
                current.endOf("day").valueOf() < Date.now()
              }
              onChange={(value) => onScheduledAtChange(value ?? undefined)}
              status={scheduleError ? "error" : undefined}
              className="w-full"
            />
            {scheduleError && (
              <span className="text-xs font-medium text-rose-600 dark:text-rose-400" role="alert">
                {scheduleError}
              </span>
            )}
          </div>
        )}
      </div>
    </header>
  );
}
