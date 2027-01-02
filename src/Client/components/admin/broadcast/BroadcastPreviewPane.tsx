"use client";

import {
  DesktopOutlined,
  EyeOutlined,
  MobileOutlined,
  ReloadOutlined,
  SendOutlined,
} from "@ant-design/icons";
import { Alert, Button, Segmented, Select, Spin, Tooltip } from "antd";
import { AdminEmptyState } from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import { useSiteSettings } from "@/services/settingsService";
import type {
  BroadcastChannel,
  BroadcastPreview,
} from "@/services/broadcastService";
import {
  isLiquidTemplateError,
  recipientKey,
  type KnownRecipient,
} from "./emailTemplates";

interface BroadcastPreviewPaneProps {
  channel: BroadcastChannel;
  preview?: BroadcastPreview;
  loading: boolean;
  errorMessage?: string;
  isSample: boolean;
  sampleAddress: string;
  selectedRecipients: string[];
  knownRecipients: Record<string, KnownRecipient>;
  previewRecipientAddress?: string;
  viewport: "desktop" | "mobile";
  onViewportChange: (next: "desktop" | "mobile") => void;
  onPreviewRecipientChange: (address: string | undefined) => void;
  onRefresh: () => void;
}

export function BroadcastPreviewPane({
  channel,
  preview,
  loading,
  errorMessage,
  isSample,
  sampleAddress,
  selectedRecipients,
  knownRecipients,
  previewRecipientAddress,
  viewport,
  onViewportChange,
  onPreviewRecipientChange,
  onRefresh,
}: BroadcastPreviewPaneProps) {
  const { dict } = useLanguage();
  const { siteName } = useSiteSettings();
  const t = dict.broadcastCompose;
  const isTelegram = channel === "telegram";

  const recipientOptions = selectedRecipients.map((address) => {
    const known = knownRecipients[recipientKey(address, channel)];
    return {
      value: address,
      label: known?.label ?? address,
    };
  });

  const activeAddress =
    previewRecipientAddress &&
    selectedRecipients.some(
      (item) =>
        recipientKey(item, channel) ===
        recipientKey(previewRecipientAddress, channel),
    )
      ? previewRecipientAddress
      : selectedRecipients[0];

  return (
    <section className="min-w-0 rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-4 sm:p-5">
      {/* Header Controls */}
      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-(--border-subtle) pb-3">
        <div className="flex min-w-0 items-center gap-2">
          <EyeOutlined className="shrink-0 text-[#235c52] dark:text-[#34d399]" />
          <h2 className="m-0 text-base font-semibold text-foreground">
            {t.previewTitle}
          </h2>
        </div>

        <div className="flex shrink-0 items-center gap-1.5">
          {!isTelegram && (
            <Segmented<"desktop" | "mobile">
              aria-label={t.previewTitle}
              value={viewport}
              onChange={onViewportChange}
              options={[
                {
                  value: "desktop",
                  label: (
                    <span className="inline-flex items-center gap-1 text-xs">
                      <DesktopOutlined />
                      <span className="max-sm:sr-only">{t.previewDesktop}</span>
                    </span>
                  ),
                },
                {
                  value: "mobile",
                  label: (
                    <span className="inline-flex items-center gap-1 text-xs">
                      <MobileOutlined />
                      <span className="max-sm:sr-only">{t.previewMobile}</span>
                    </span>
                  ),
                },
              ]}
            />
          )}
          <Tooltip title={t.previewRefresh}>
            <Button
              type="text"
              size="small"
              icon={<ReloadOutlined spin={loading} className="text-xs" />}
              onClick={onRefresh}
              aria-label={t.previewRefresh}
              className="!min-h-[36px] !min-w-[36px] !h-9 !w-9 !rounded-lg text-[var(--text-secondary)] hover:!text-[#235c52] dark:hover:!text-[#34d399] hover:!bg-[var(--surface-muted)]"
            />
          </Tooltip>
        </div>
      </div>

      {/* Preview Target & Rendered Subject Line */}
      <div className="mt-3 space-y-2 wrap-anywhere rounded-xl bg-(--surface-muted) p-3 text-[13px]">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <span className="text-[var(--text-secondary)]">
            {t.previewTargetPlaceholder}:
          </span>
          {isSample ? (
            <Tooltip title={sampleAddress}>
              <span className="inline-flex items-center rounded-md border border-[var(--border-subtle)] bg-[var(--surface-card)] px-2.5 py-0.5 text-[11px] font-medium text-[var(--text-secondary)]">
                {t.previewSampleBadge} ({sampleAddress})
              </span>
            </Tooltip>
          ) : (
            <Select
              aria-label={t.previewTargetPlaceholder}
              value={activeAddress}
              options={recipientOptions}
              onChange={(value) => onPreviewRecipientChange(value)}
              placeholder={t.previewTargetPlaceholder}
              className="min-w-[160px] max-w-[240px] text-xs"
            />
          )}
        </div>
        <div className="border-t border-[var(--border-subtle)] pt-1.5">
          <span className="text-[var(--text-secondary)]">
            {t.previewSubjectLabel}{" "}
          </span>
          <span className="font-semibold text-[var(--foreground)]">
            {preview?.subject || t.previewEmptySubject}
          </span>
        </div>
      </div>

      {/* Non-destructive Preview / Liquid Compile Error */}
      {errorMessage && (
        <Alert
          showIcon
          type="warning"
          title={
            isLiquidTemplateError(errorMessage)
              ? t.previewTemplateErrorTitle
              : t.previewErrorTitle
          }
          description={errorMessage}
          className="mt-3 rounded-lg text-xs"
        />
      )}

      {/* Preview Stage */}
      <div className="mt-3 rounded-xl border border-(--border-subtle) bg-(--surface-muted) p-2">
        {!preview ? (
          <div className="grid min-h-[380px] place-items-center">
            {loading ? (
              <div className="flex flex-col items-center gap-2 text-xs text-[var(--text-secondary)]">
                <Spin />
                <span>{t.previewLoading}</span>
              </div>
            ) : (
              <AdminEmptyState
                icon={<EyeOutlined />}
                title={t.previewEmptyHint}
              />
            )}
          </div>
        ) : isTelegram ? (
          <div className="rounded-xl border border-sky-200/70 bg-sky-50/40 p-4 dark:border-sky-900/50 dark:bg-sky-950/20">
            <div className="max-w-full rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-card)] p-4">
              <div className="mb-2 flex items-center gap-2 border-b border-[var(--border-subtle)] pb-2">
                <span className="flex h-5 w-5 items-center justify-center rounded-full bg-sky-600 text-[10px] text-white">
                  <SendOutlined />
                </span>
                <span className="text-xs font-semibold text-[var(--foreground)]">
                  {siteName} Bot
                </span>
              </div>
              <pre className="m-0 whitespace-pre-wrap break-words font-sans text-sm leading-relaxed text-[var(--foreground)]">
                {`${preview.subject}\n\n${preview.content}`}
              </pre>
            </div>
          </div>
        ) : (
          <div className="flex justify-center">
            <div
              className={`transition-all duration-150 ${
                viewport === "mobile"
                  ? "w-[375px] max-w-full overflow-hidden rounded-xl border-4 border-slate-700 bg-white"
                  : "w-full"
              }`}
            >
              <iframe
                title="Email broadcast preview"
              className="block h-[clamp(320px,53vh,560px)] w-full rounded-lg bg-white"
              referrerPolicy="no-referrer"
                sandbox=""
                srcDoc={preview.content}
              />
            </div>
          </div>
        )}
      </div>
    </section>
  );
}
