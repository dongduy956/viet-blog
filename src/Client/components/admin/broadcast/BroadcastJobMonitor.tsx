"use client";

import Link from "next/link";
import { useMemo } from "react";
import {
  BarChartOutlined,
  CheckCircleOutlined,
  ClockCircleOutlined,
  EyeOutlined,
  ReloadOutlined,
  WarningOutlined,
} from "@ant-design/icons";
import { Alert, Button, Descriptions, Progress, Tooltip } from "antd";
import {
  AdminStatusBadge,
  type AdminStatusTone,
} from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import {
  parseBroadcastJobResult,
  type BroadcastChannel,
  type BroadcastJob,
  type BroadcastJobStatus,
} from "@/services/broadcastService";

interface BroadcastJobMonitorProps {
  job: BroadcastJob;
  channel: BroadcastChannel;
  submittedRecipientTotal: number;
  realtimeError?: string;
  canViewHistory: boolean;
  onRefresh: () => void;
  onEditAsNew: () => void;
  onResetTemplate: () => void;
  onShowPreview?: () => void;
}

function formatDate(value: string | undefined, locale: string) {
  if (!value) return "—";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "—";
  return new Intl.DateTimeFormat(locale === "en" ? "en-US" : "vi-VN", {
    dateStyle: "short",
    timeStyle: "medium",
  }).format(date);
}

export function BroadcastJobMonitor({
  job,
  channel,
  submittedRecipientTotal,
  realtimeError,
  canViewHistory,
  onRefresh,
  onEditAsNew,
  onResetTemplate,
  onShowPreview,
}: BroadcastJobMonitorProps) {
  const { locale, dict } = useLanguage();
  const t = dict.broadcastCompose;
  const isTelegram = channel === "telegram";

  const statusMeta: Record<
    BroadcastJobStatus,
    { tone: AdminStatusTone; label: string }
  > = {
    Pending: { tone: "neutral", label: t.monitorStatusPending },
    Processing: { tone: "info", label: t.monitorStatusProcessing },
    Completed: { tone: "success", label: t.monitorStatusCompleted },
    Failed: { tone: "danger", label: t.monitorStatusFailed },
    Cancelled: { tone: "neutral", label: t.monitorStatusCancelled },
  };

  const result = useMemo(
    () => parseBroadcastJobResult(job.resultJson),
    [job.resultJson],
  );
  const jobTotal = result?.total || submittedRecipientTotal;
  const progressPercent =
    jobTotal > 0
      ? Math.min(100, Math.round(((job.rowsWritten ?? 0) / jobTotal) * 100))
      : 0;

  return (
    <section
      className="space-y-4 rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-4 sm:p-5"
      data-testid="broadcast-job-monitor"
    >
      {/* Header */}
      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-[var(--border-subtle)] pb-3">
        <div className="flex flex-wrap items-center gap-2">
          <h2 className="m-0 text-base font-semibold text-foreground tabular-nums">
            {t.monitorTitlePrefix} #{job.id}
          </h2>
          <AdminStatusBadge
            tone={statusMeta[job.status].tone}
            label={statusMeta[job.status].label}
          />
        </div>

        <div className="flex items-center gap-1.5">
          {onShowPreview && (
            <Button
              size="small"
              icon={<EyeOutlined className="text-xs" />}
              onClick={onShowPreview}
              className="!min-h-[36px] !rounded-lg !border-[var(--border-subtle)] !bg-[var(--surface-card)] text-xs !text-[var(--foreground)]"
            >
              {t.monitorShowPreviewBtn}
            </Button>
          )}
          <Tooltip title={t.monitorRefreshTooltip}>
            <Button
              type="text"
              size="small"
              icon={<ReloadOutlined className="text-xs" />}
              onClick={onRefresh}
              aria-label={t.monitorRefreshTooltip}
              className="!min-h-[36px] !min-w-[36px] !h-9 !w-9 !rounded-lg text-[var(--text-secondary)] hover:!text-[#235c52] dark:hover:!text-[#34d399] hover:!bg-[var(--surface-muted)]"
            />
          </Tooltip>
        </div>
      </div>

      {/* Progress */}
      <div>
        <div className="mb-1 flex justify-between text-sm text-text-secondary tabular-nums">
          <span>{t.monitorProgressLabel}</span>
          <span className="font-semibold text-[var(--foreground)]">
            {job.rowsWritten} / {jobTotal || "?"}
          </span>
        </div>
        <Progress
          percent={progressPercent}
          size="small"
          status={
            job.status === "Failed"
              ? "exception"
              : job.status === "Completed"
                ? "success"
                : "active"
          }
          strokeColor={job.status === "Failed" ? "#e11d48" : "#235c52"}
        />
      </div>

      {/* Alerts */}
      {realtimeError && (
        <Alert
          showIcon
          type="warning"
          title={realtimeError}
          className="rounded-lg text-xs"
        />
      )}
      {job.status === "Pending" && job.scheduledAt && (
        <Alert
          showIcon
          type="info"
          icon={<ClockCircleOutlined />}
          title={t.monitorScheduledAlertTitle}
          description={`${t.monitorScheduledAlertPrefix} ${formatDate(job.scheduledAt, locale)}.`}
          className="rounded-lg text-xs"
        />
      )}
      {job.status === "Failed" && (
        <Alert
          showIcon
          type="error"
          title={t.monitorFailedAlertTitle}
          description={job.error || t.monitorFailedFallback}
          className="rounded-lg text-xs"
        />
      )}
      {job.status === "Completed" && result && result.failed === 0 && (
        <Alert
          showIcon
          type="success"
          icon={<CheckCircleOutlined />}
          title={
            isTelegram ? t.monitorCompletedTelegramMsg : t.monitorCompletedEmailMsg
          }
          className="rounded-lg text-xs"
        />
      )}
      {job.status === "Completed" && result && result.failed > 0 && (
        <Alert
          showIcon
          type="warning"
          icon={<WarningOutlined />}
          title={t.monitorPartialTitle}
          description={`${result.failed} ${
            isTelegram
              ? t.monitorPartialTelegramPrefix
              : t.monitorPartialEmailPrefix
          }`}
          className="rounded-lg text-xs"
        />
      )}

      {/* Stat Trio */}
      {result && (
        <div className="grid grid-cols-3 gap-2 rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-muted)] p-2.5 text-center tabular-nums">
          <div>
            <div className="text-xs text-[var(--text-secondary)]">
              {t.monitorTotal}
            </div>
            <div className="text-base font-bold text-[var(--foreground)]">
              {result.total}
            </div>
          </div>
          <div>
            <div className="text-xs text-[var(--text-secondary)]">
              {t.monitorSucceeded}
            </div>
            <div className="text-base font-bold text-[#235c52] dark:text-[#34d399]">
              {result.succeeded}
            </div>
          </div>
          <div>
            <div className="text-xs text-[var(--text-secondary)]">
              {t.monitorFailed}
            </div>
            <div
              className={`text-base font-bold ${
                result.failed
                  ? "text-rose-600 dark:text-rose-400"
                  : "text-[var(--text-secondary)]"
              }`}
            >
              {result.failed}
            </div>
          </div>
        </div>
      )}

      {/* Metadata */}
      <Descriptions
        size="small"
        column={1}
        className="text-xs"
        items={[
          {
            key: "channel",
            label: t.monitorMetaChannel,
            children: job.format || channel,
          },
          {
            key: "attempts",
            label: t.monitorMetaAttempts,
            children: <span className="tabular-nums">{job.attempts}</span>,
          },
          {
            key: "created",
            label: t.monitorMetaCreated,
            children: (
              <span className="tabular-nums">
                {formatDate(job.createdAt, locale)}
              </span>
            ),
          },
          {
            key: "scheduled",
            label: t.monitorMetaScheduled,
            children: (
              <span className="tabular-nums">
                {formatDate(job.scheduledAt, locale)}
              </span>
            ),
          },
          {
            key: "started",
            label: t.monitorMetaStarted,
            children: (
              <span className="tabular-nums">
                {formatDate(job.startedAt, locale)}
              </span>
            ),
          },
          {
            key: "completed",
            label: t.monitorMetaCompleted,
            children: (
              <span className="tabular-nums">
                {formatDate(job.completedAt, locale)}
              </span>
            ),
          },
        ]}
      />

      {/* Failures */}
      {result && result.failures.length > 0 && (
        <div>
          <div className="mb-1.5 text-xs font-semibold text-rose-600 dark:text-rose-400 tabular-nums">
            {isTelegram ? t.monitorFailedTelegramList : t.monitorFailedEmailList}{" "}
            ({result.failures.length})
          </div>
          <div className="max-h-40 overflow-y-auto rounded-lg border border-[var(--border-subtle)] divide-y divide-[var(--border-subtle)] text-xs">
            {result.failures.map((failure) => (
              <div key={failure.address} className="px-2.5 py-1.5">
                <span className="font-semibold text-[var(--foreground)]">
                  {failure.address}:{" "}
                </span>
                <span className="text-rose-600 dark:text-rose-400">
                  {failure.error}
                </span>
              </div>
            ))}
          </div>
        </div>
      )}

      {/* Actions */}
      <div className="flex flex-col gap-2 border-t border-[var(--border-subtle)] pt-3">
        {canViewHistory && (
          <div className="flex flex-wrap gap-2">
            <Link
              href={`/admin/broadcasts/${job.id}/tracking`}
              className="flex-1 inline-flex items-center justify-center gap-1.5 min-h-[44px] sm:min-h-[36px] sm:h-9 px-3 rounded-lg !bg-[#235c52] hover:!bg-[#1b4941] dark:!bg-[#2a6f63] dark:hover:!bg-[#358376] text-xs font-semibold !text-white hover:!text-white no-underline transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
            >
              <BarChartOutlined className="text-xs" />
              <span>{t.monitorTrackingBtn}</span>
            </Link>
            <Link
              href={`/admin/broadcasts/${job.id}`}
              className="inline-flex items-center justify-center min-h-[44px] sm:min-h-[36px] sm:h-9 px-3 rounded-lg border border-[var(--border-subtle)] !bg-[var(--surface-card)] hover:!bg-[var(--surface-muted)] text-xs font-medium !text-[var(--foreground)] no-underline transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
            >
              {t.monitorDetailBtn}
            </Link>
          </div>
        )}

        <div className="flex flex-wrap gap-2">
          <Button
            onClick={onEditAsNew}
            className="flex-1 !min-h-[44px] sm:!min-h-[36px] sm:!h-9 !rounded-lg !border-[var(--border-subtle)] !bg-[var(--surface-card)] hover:!bg-[var(--surface-muted)] text-xs font-medium !text-[var(--foreground)]"
          >
            {t.monitorEditAsNewBtn}
          </Button>
          <Button
            type="dashed"
            onClick={onResetTemplate}
            className="!min-h-[44px] sm:!min-h-[36px] sm:!h-9 !rounded-lg text-xs"
          >
            {t.monitorResetTemplateBtn}
          </Button>
        </div>
      </div>
    </section>
  );
}
