"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { App, Form, Modal, Segmented } from "antd";
import type { Dayjs } from "dayjs";
import { LiquidHtmlEditor } from "@/components/admin/LiquidHtmlEditor";
import { BroadcastJobMonitor } from "@/components/admin/broadcast/BroadcastJobMonitor";
import { BroadcastPreviewPane } from "@/components/admin/broadcast/BroadcastPreviewPane";
import { BroadcastTopBar } from "@/components/admin/broadcast/BroadcastTopBar";
import { EmailVisualEditor } from "@/components/admin/broadcast/EmailVisualEditor";
import { LiquidVariableMenu } from "@/components/admin/broadcast/LiquidVariableMenu";
import { RecipientPickerDrawer } from "@/components/admin/broadcast/RecipientPickerDrawer";
import { RecipientsBar } from "@/components/admin/broadcast/RecipientsBar";
import {
  INITIAL_EMAIL_SUBJECT,
  INITIAL_EMAIL_VISUAL_DRAFT,
  INITIAL_TELEGRAM_CONTENT,
  INITIAL_TELEGRAM_SUBJECT,
  TELEGRAM_MAX_MESSAGE_LENGTH,
  buildEmailHtmlFromVisual,
  hasUnsavedComposerChanges,
  insertAtCursor,
  isComposerLocked,
  normalizeRecipients,
  recipientKey,
  resolvePreviewRecipient,
  sanitizeEmailUrl,
  syncPostSubmitPaneState,
  telegramMessageLength,
  type EmailPresetId,
  type EmailVisualDraft,
  type KnownRecipient,
} from "@/components/admin/broadcast/emailTemplates";
import { useLanguage } from "@/contexts/LanguageContext";
import { useBroadcastJobSocket } from "@/hooks/useBroadcastJobSocket";
import {
  getApiErrorMessage,
  type TelegramSubscriberProfile,
} from "@/libs/api";
import {
  applyBroadcastJobSocketMessage,
  createBroadcast,
  getBroadcastJob,
  previewBroadcast,
  type BroadcastChannel,
  type BroadcastJob,
  type BroadcastJobSocketMessage,
  type BroadcastPreview,
} from "@/services/broadcastService";
import {
  useNewsletterSubscriptions,
  useTelegramSubscriptions,
} from "@/services/notificationService";
import { ACTION_BITS, hasPermission } from "../../_layout/permissions";
import { useCurrentAdminAccess } from "../../_layout/useAdminAccess";

interface BroadcastFormValues {
  channel: BroadcastChannel;
  recipients: string[];
  subject: string;
  content: string;
}

type EmailEditorMode = "visual" | "html";
type MobilePane = "compose" | "preview" | "monitor";

function telegramDisplayName(subscriber: TelegramSubscriberProfile) {
  const fullName = [subscriber.firstName, subscriber.lastName]
    .filter(Boolean)
    .join(" ")
    .trim();
  return (
    fullName ||
    (subscriber.telegramUsername
      ? `@${subscriber.telegramUsername}`
      : `Telegram ${subscriber.telegramUserId}`)
  );
}

function telegramOptionLabel(subscriber: TelegramSubscriberProfile) {
  const username = subscriber.telegramUsername
    ? ` · @${subscriber.telegramUsername}`
    : "";
  return `${telegramDisplayName(subscriber)}${username} · ID ${subscriber.telegramUserId}`;
}

export default function NewsletterBroadcastPage() {
  const { message } = App.useApp();
  const access = useCurrentAdminAccess();
  const { locale, dict } = useLanguage();
  const t = dict.broadcastCompose;

  const canReadSubscribers = hasPermission(
    access,
    "notifications",
    ACTION_BITS.read,
  );
  const canViewHistory = canReadSubscribers;

  const [form] = Form.useForm<BroadcastFormValues>();
  const initialEmailHtml = useMemo(
    () => buildEmailHtmlFromVisual(INITIAL_EMAIL_VISUAL_DRAFT, "standard"),
    [],
  );

  const [debouncedSearch, setDebouncedSearch] = useState("");
  const searchTimerRef = useRef<number | undefined>(undefined);

  const [knownRecipients, setKnownRecipients] = useState<
    Record<string, KnownRecipient>
  >({});
  const [drawerOpen, setDrawerOpen] = useState(false);

  const [scheduleMode, setScheduleMode] = useState<"immediate" | "scheduled">(
    "immediate",
  );
  const [scheduledAt, setScheduledAt] = useState<Dayjs | undefined>(undefined);
  const [scheduleError, setScheduleError] = useState<string>("");

  const [emailMode, setEmailMode] = useState<EmailEditorMode>("visual");
  const [emailPreset, setEmailPreset] = useState<EmailPresetId>("standard");
  const [visualDraft, setVisualDraft] = useState<EmailVisualDraft>(
    INITIAL_EMAIL_VISUAL_DRAFT,
  );
  const [htmlCustomized, setHtmlCustomized] = useState(false);
  const [visualErrors, setVisualErrors] = useState<{
    heading?: string;
    body?: string;
    cta?: string;
  }>({});

  const [creating, setCreating] = useState(false);
  const submitInFlight = useRef(false);

  const [preview, setPreview] = useState<BroadcastPreview | undefined>(undefined);
  const [previewLoading, setPreviewLoading] = useState(false);
  const [previewError, setPreviewError] = useState<string>("");
  const [previewViewport, setPreviewViewport] = useState<"desktop" | "mobile">(
    "desktop",
  );
  const [previewRecipientAddress, setPreviewRecipientAddress] = useState<
    string | undefined
  >(undefined);
  const previewRequestIdRef = useRef(0);

  const [job, setJob] = useState<BroadcastJob | undefined>(undefined);
  const [submittedRecipientTotal, setSubmittedRecipientTotal] = useState(0);
  const [realtimeError, setRealtimeError] = useState("");
  const [rightPaneView, setRightPaneView] = useState<"monitor" | "preview">(
    "monitor",
  );
  const [mobilePane, setMobilePane] = useState<MobilePane>("compose");

  const subjectInputRef = useRef<HTMLInputElement>(null);
  const subjectSelectionRef = useRef<{ start: number; end: number } | null>(
    null,
  );
  const telegramBodyRef = useRef<HTMLTextAreaElement>(null);
  const telegramSelectionRef = useRef<{ start: number; end: number } | null>(
    null,
  );

  const watchedRecipients = Form.useWatch("recipients", form);
  const watchedChannel = Form.useWatch("channel", form) || "email";
  const watchedSubject = Form.useWatch("subject", form) ?? "";
  const watchedContent = Form.useWatch("content", form) ?? "";

  const selectedRecipients = useMemo(
    () => watchedRecipients ?? [],
    [watchedRecipients],
  );
  const isLocked = isComposerLocked(Boolean(job), creating);
  const isTelegram = watchedChannel === "telegram";

  useEffect(() => {
    return () => {
      if (searchTimerRef.current !== undefined) {
        window.clearTimeout(searchTimerRef.current);
      }
    };
  }, []);

  const handleSearchSubscribers = useCallback((value: string) => {
    if (searchTimerRef.current !== undefined) {
      window.clearTimeout(searchTimerRef.current);
    }
    searchTimerRef.current = window.setTimeout(() => {
      setDebouncedSearch(value.trim());
    }, 300);
  }, []);

  const subscriberParams = useMemo(
    () => ({
      limit: 50,
      search: debouncedSearch || undefined,
      isActive: true,
    }),
    [debouncedSearch],
  );

  const emailSubscriptions = useNewsletterSubscriptions(
    subscriberParams,
    { keepPreviousData: true },
    canReadSubscribers && !isTelegram,
  );
  const telegramSubscriptions = useTelegramSubscriptions(
    subscriberParams,
    { keepPreviousData: true },
    canReadSubscribers && isTelegram,
  );

  const subscriberError = isTelegram
    ? telegramSubscriptions.error
    : emailSubscriptions.error;
  const subscribersLoading =
    canReadSubscribers &&
    (isTelegram ? telegramSubscriptions.isLoading : emailSubscriptions.isLoading);

  const subscriberOptions = useMemo(() => {
    const options = new Map<string, { value: string; label: string }>();
    if (isTelegram) {
      for (const subscriber of telegramSubscriptions.data?.subscribers ?? []) {
        const address = subscriber.telegramUserId.toString();
        options.set(address, {
          value: address,
          label: telegramOptionLabel(subscriber),
        });
      }
    } else {
      for (const subscriber of emailSubscriptions.data?.subscribers ?? []) {
        options.set(subscriber.email.toLowerCase(), {
          value: subscriber.email,
          label: subscriber.email,
        });
      }
    }

    for (const address of selectedRecipients) {
      const trimmed = address.trim();
      if (!trimmed) continue;
      const key = recipientKey(trimmed, watchedChannel);
      options.set(key, {
        value: trimmed,
        label: knownRecipients[key]?.label ?? trimmed,
      });
    }
    return [...options.values()];
  }, [
    emailSubscriptions.data?.subscribers,
    isTelegram,
    knownRecipients,
    selectedRecipients,
    telegramSubscriptions.data?.subscribers,
    watchedChannel,
  ]);

  const applyChannelReset = useCallback(
    (nextChannel: BroadcastChannel) => {
      previewRequestIdRef.current += 1;
      setPreviewLoading(false);
      const nextHtml = buildEmailHtmlFromVisual(
        INITIAL_EMAIL_VISUAL_DRAFT,
        "standard",
      );
      setKnownRecipients({});
      setDebouncedSearch("");
      setEmailMode("visual");
      setEmailPreset("standard");
      setVisualDraft(INITIAL_EMAIL_VISUAL_DRAFT);
      setHtmlCustomized(false);
      setVisualErrors({});
      setPreview(undefined);
      setPreviewError("");
      setPreviewRecipientAddress(undefined);
      setScheduleError("");

      form.setFieldsValue({
        channel: nextChannel,
        recipients: [],
        subject:
          nextChannel === "telegram"
            ? INITIAL_TELEGRAM_SUBJECT
            : INITIAL_EMAIL_SUBJECT,
        content:
          nextChannel === "telegram" ? INITIAL_TELEGRAM_CONTENT : nextHtml,
      });
      form.setFields([
        { name: "recipients", errors: [] },
        { name: "subject", errors: [] },
        { name: "content", errors: [] },
      ]);
    },
    [form],
  );

  useEffect(() => {
    const requestedChannel = new URLSearchParams(window.location.search).get(
      "channel",
    );
    if (
      requestedChannel === "telegram" &&
      form.getFieldValue("channel") !== "telegram"
    ) {
      const timer = window.setTimeout(() => applyChannelReset("telegram"), 0);
      return () => window.clearTimeout(timer);
    }
  }, [applyChannelReset, form]);

  const handleChannelChange = (nextChannel: BroadcastChannel) => {
    if (nextChannel === watchedChannel || isLocked) return;

    const dirty = hasUnsavedComposerChanges({
      channel: watchedChannel,
      subject: watchedSubject,
      content: watchedContent,
      visualDraft,
      emailMode,
      htmlCustomized,
      recipientCount: selectedRecipients.length,
    });

    if (!dirty) {
      applyChannelReset(nextChannel);
      return;
    }

    Modal.confirm({
      title: t.channelSwitchConfirmTitle,
      content: t.channelSwitchConfirmDesc,
      okText: t.channelSwitchConfirmOk,
      cancelText: t.channelSwitchConfirmCancel,
      onOk: () => applyChannelReset(nextChannel),
    });
  };

  const handleEmailModeChange = (nextMode: EmailEditorMode) => {
    if (nextMode === emailMode || isLocked) return;

    if (nextMode === "html") {
      const syncedHtml = buildEmailHtmlFromVisual(visualDraft, emailPreset);
      form.setFieldValue("content", syncedHtml);
      setVisualErrors({});
      setEmailMode("html");
      return;
    }

    if (!htmlCustomized) {
      const syncedHtml = buildEmailHtmlFromVisual(visualDraft, emailPreset);
      form.setFieldValue("content", syncedHtml);
      setEmailMode("visual");
      return;
    }

    Modal.confirm({
      title: t.htmlSwitchConfirmTitle,
      content: t.htmlSwitchConfirmDesc,
      okText: t.htmlSwitchConfirmOk,
      cancelText: t.htmlSwitchConfirmCancel,
      onOk: () => {
        const syncedHtml = buildEmailHtmlFromVisual(visualDraft, emailPreset);
        form.setFieldValue("content", syncedHtml);
        setHtmlCustomized(false);
        setEmailMode("visual");
      },
    });
  };

  const handleVisualDraftChange = (nextDraft: EmailVisualDraft) => {
    setVisualDraft(nextDraft);
    setVisualErrors((prev) => ({
      heading:
        nextDraft.heading.trim() !== "" ? undefined : prev.heading,
      body: nextDraft.body.trim() !== "" ? undefined : prev.body,
      cta:
        prev.cta &&
        ((!nextDraft.ctaLabel.trim() && !nextDraft.ctaUrl.trim()) ||
          (Boolean(nextDraft.ctaLabel.trim()) &&
            Boolean(sanitizeEmailUrl(nextDraft.ctaUrl))))
          ? undefined
          : prev.cta,
    }));
    const html = buildEmailHtmlFromVisual(nextDraft, emailPreset);
    form.setFieldValue("content", html);
  };

  const handlePresetChange = (nextPreset: EmailPresetId) => {
    setEmailPreset(nextPreset);
    const html = buildEmailHtmlFromVisual(visualDraft, nextPreset);
    form.setFieldValue("content", html);
  };

  const rememberSubscriber = (address: string) => {
    if (isTelegram) {
      const subscriber = telegramSubscriptions.data?.subscribers.find(
        (candidate) => candidate.telegramUserId.toString() === address,
      );
      if (subscriber) {
        setKnownRecipients((current) => ({
          ...current,
          [address]: {
            id: subscriber.id,
            displayName: telegramDisplayName(subscriber),
            label: telegramOptionLabel(subscriber),
          },
        }));
      }
      return;
    }

    const subscriber = emailSubscriptions.data?.subscribers.find(
      (candidate) => candidate.email.toLowerCase() === address.toLowerCase(),
    );
    if (subscriber) {
      setKnownRecipients((current) => ({
        ...current,
        [subscriber.email.toLowerCase()]: {
          id: subscriber.id,
          label: subscriber.email,
        },
      }));
    }
  };

  const resolvedPreviewTarget = useMemo(
    () =>
      resolvePreviewRecipient(
        watchedChannel,
        selectedRecipients,
        knownRecipients,
        previewRecipientAddress,
        locale,
      ),
    [
      knownRecipients,
      locale,
      previewRecipientAddress,
      selectedRecipients,
      watchedChannel,
    ],
  );

  const runPreview = useCallback(
    async (
      targetChannel: BroadcastChannel,
      targetSubject: string,
      targetContent: string,
      targetAddress: string,
      targetDisplayName: string,
    ) => {
      if (!targetSubject.trim() || !targetContent.trim()) {
        previewRequestIdRef.current += 1;
        setPreviewLoading(false);
        return;
      }
      const requestId = ++previewRequestIdRef.current;
      setPreviewLoading(true);
      try {
        const rendered = await previewBroadcast({
          channel: targetChannel,
          subject: targetSubject,
          content: targetContent,
          recipientAddress: targetAddress,
          recipientDisplayName: targetDisplayName,
        });
        if (requestId !== previewRequestIdRef.current) return;
        setPreview(rendered);
        setPreviewError("");
      } catch (err) {
        if (requestId !== previewRequestIdRef.current) return;
        setPreviewError(getApiErrorMessage(err));
      } finally {
        if (requestId === previewRequestIdRef.current) {
          setPreviewLoading(false);
        }
      }
    },
    [],
  );

  useEffect(() => {
    previewRequestIdRef.current += 1;
    if (!watchedSubject.trim() || !watchedContent.trim()) {
      const clearTimer = window.setTimeout(() => {
        setPreviewLoading(false);
        setPreviewError("");
      }, 0);
      return () => window.clearTimeout(clearTimer);
    }
    const timer = window.setTimeout(() => {
      void runPreview(
        watchedChannel,
        watchedSubject,
        watchedContent,
        resolvedPreviewTarget.address,
        resolvedPreviewTarget.displayName,
      );
    }, 450);
    return () => window.clearTimeout(timer);
  }, [
    resolvedPreviewTarget.address,
    resolvedPreviewTarget.displayName,
    runPreview,
    watchedChannel,
    watchedContent,
    watchedSubject,
  ]);

  const handleManualPreviewRefresh = () => {
    void runPreview(
      watchedChannel,
      watchedSubject,
      watchedContent,
      resolvedPreviewTarget.address,
      resolvedPreviewTarget.displayName,
    );
  };

  const handleJobSocketMessage = useCallback(
    (socketMessage: BroadcastJobSocketMessage) => {
      if (!socketMessage.jobId || socketMessage.jobId !== job?.id) return;
      if (socketMessage.type === "broadcast-job-missing") {
        setRealtimeError(t.monitorSocketMissing);
        return;
      }
      if (socketMessage.type !== "broadcast-job-changed") return;
      setJob((current) =>
        current ? applyBroadcastJobSocketMessage(current, socketMessage) : current,
      );
      setRealtimeError("");
    },
    [job?.id, t.monitorSocketMissing],
  );
  useBroadcastJobSocket(job?.id ? [job.id] : [], handleJobSocketMessage);

  const insertIntoSubject = (snippet: string) => {
    if (isLocked) return;
    const current = String(form.getFieldValue("subject") ?? "");
    const { nextValue, nextCaret } = insertAtCursor(
      current,
      snippet,
      subjectSelectionRef.current?.start,
      subjectSelectionRef.current?.end,
    );
    form.setFieldValue("subject", nextValue);
    subjectSelectionRef.current = { start: nextCaret, end: nextCaret };
    window.requestAnimationFrame(() => {
      const el = subjectInputRef.current;
      if (!el) return;
      el.focus();
      el.setSelectionRange(nextCaret, nextCaret);
    });
  };

  const insertIntoTelegramBody = (snippet: string) => {
    if (isLocked) return;
    const current = String(form.getFieldValue("content") ?? "");
    const { nextValue, nextCaret } = insertAtCursor(
      current,
      snippet,
      telegramSelectionRef.current?.start,
      telegramSelectionRef.current?.end,
    );
    form.setFieldValue("content", nextValue);
    telegramSelectionRef.current = { start: nextCaret, end: nextCaret };
    window.requestAnimationFrame(() => {
      const el = telegramBodyRef.current;
      if (!el) return;
      el.focus();
      el.setSelectionRange(nextCaret, nextCaret);
    });
  };

  const handleSubmit = async (values: BroadcastFormValues) => {
    if (submitInFlight.current) return;

    if (scheduleMode === "scheduled") {
      if (!scheduledAt || !scheduledAt.isValid()) {
        setScheduleError(t.scheduleRequiredError);
        return;
      }
      if (scheduledAt.valueOf() <= Date.now()) {
        setScheduleError(t.scheduleFutureError);
        return;
      }
    }
    setScheduleError("");

    let finalContent = values.content;
    if (values.channel === "email" && emailMode === "visual") {
      const nextErrors: { heading?: string; body?: string; cta?: string } = {};
      if (!visualDraft.heading.trim()) nextErrors.heading = t.headingRequiredError;
      if (!visualDraft.body.trim()) nextErrors.body = t.bodyRequiredError;

      const hasCtaLabel = Boolean(visualDraft.ctaLabel.trim());
      const hasCtaUrl = Boolean(visualDraft.ctaUrl.trim());
      if (hasCtaLabel !== hasCtaUrl) {
        nextErrors.cta = t.ctaPairError;
      } else if (hasCtaLabel && !sanitizeEmailUrl(visualDraft.ctaUrl)) {
        nextErrors.cta = t.ctaUrlInvalidError;
      }

      if (nextErrors.heading || nextErrors.body || nextErrors.cta) {
        setVisualErrors(nextErrors);
        return;
      }
      setVisualErrors({});
      finalContent = buildEmailHtmlFromVisual(visualDraft, emailPreset);
    }

    const recipients = normalizeRecipients(values.recipients, values.channel);
    submitInFlight.current = true;
    setCreating(true);
    try {
      const created = await createBroadcast({
        channel: values.channel,
        subject: values.subject.trim(),
        content: finalContent,
        recipients: recipients.map((address) => {
          const subscriber = knownRecipients[recipientKey(address, values.channel)];
          return {
            subscriberId: subscriber?.id ?? 0,
            address,
            displayName: subscriber?.displayName,
          };
        }),
        scheduledAt:
          scheduleMode === "scheduled" ? scheduledAt?.toISOString() : undefined,
      });
      setSubmittedRecipientTotal(recipients.length);
      setJob(created);
      setRightPaneView("monitor");
      setMobilePane("monitor");
      setRealtimeError("");
      message.success(
        scheduleMode === "scheduled"
          ? `${t.submitSuccessScheduled} (#${created.id}).`
          : `${t.submitSuccessImmediate} #${created.id}.`,
      );
    } catch (submitError) {
      message.error(getApiErrorMessage(submitError, t.submitFailed));
    } finally {
      submitInFlight.current = false;
      setCreating(false);
    }
  };

  const refreshJob = async () => {
    if (!job?.id) return;
    try {
      setJob(await getBroadcastJob(job.id));
      setRealtimeError("");
    } catch (refreshError) {
      message.error(getApiErrorMessage(refreshError, t.monitorRefreshError));
    }
  };

  const handleEditAsNew = () => {
    setJob(undefined);
    setSubmittedRecipientTotal(0);
    setRealtimeError("");
    setRightPaneView("preview");
    setMobilePane("compose");
  };

  const handleResetTemplate = () => {
    setJob(undefined);
    setSubmittedRecipientTotal(0);
    setRealtimeError("");
    setScheduleMode("immediate");
    setScheduledAt(undefined);
    applyChannelReset(watchedChannel);
    setRightPaneView("preview");
    setMobilePane("compose");
  };

  const handlePostSubmitViewChange = (nextView: "monitor" | "preview") => {
    const synced = syncPostSubmitPaneState(nextView, mobilePane, rightPaneView);
    setRightPaneView(synced.rightPaneView);
    setMobilePane(synced.mobilePane);
  };

  const handleMobilePaneChange = (nextPane: MobilePane) => {
    setMobilePane(nextPane);
    if (nextPane === "monitor" || nextPane === "preview") {
      setRightPaneView(nextPane);
    }
  };

  const tgTotalChars = telegramMessageLength(watchedSubject, watchedContent);
  const backHref = isTelegram
    ? "/admin/telegram-subscriptions"
    : "/admin/newsletter-subscriptions";

  return (
    <div className="w-full max-w-full space-y-4">
      <BroadcastTopBar
        channel={watchedChannel}
        scheduleMode={scheduleMode}
        scheduledAt={scheduledAt}
        scheduleError={scheduleError}
        recipientCount={selectedRecipients.length}
        submitting={creating}
        locked={isLocked}
        canViewHistory={canViewHistory}
        backHref={canReadSubscribers ? backHref : undefined}
        jobStatus={job?.status}
        onChannelChange={handleChannelChange}
        onScheduleModeChange={(mode) => {
          setScheduleMode(mode);
          setScheduleError("");
          if (mode === "immediate") setScheduledAt(undefined);
        }}
        onScheduledAtChange={(value) => {
          setScheduledAt(value);
          setScheduleError("");
        }}
        onSubmitClick={() => form.submit()}
      />

      <Form<BroadcastFormValues>
        form={form}
        layout="vertical"
        initialValues={{
          channel: "email",
          recipients: [],
          subject: INITIAL_EMAIL_SUBJECT,
          content: initialEmailHtml,
        }}
        onFinish={handleSubmit}
        className="space-y-4"
      >
        <Form.Item name="channel" hidden>
          <input type="hidden" />
        </Form.Item>

        <RecipientsBar
          channel={watchedChannel}
          recipientCount={selectedRecipients.length}
          canReadSubscribers={canReadSubscribers}
          subscribersLoading={subscribersLoading}
          subscriberError={subscriberError}
          subscriberOptions={subscriberOptions}
          disabled={isLocked}
          onSearchSubscribers={handleSearchSubscribers}
          onSelectSubscriber={rememberSubscriber}
          onClearAll={() => form.setFieldValue("recipients", [])}
          onOpenDrawer={() => setDrawerOpen(true)}
        />

        {/* Responsive Pane Switcher below xl */}
        <div className="xl:hidden">
          <Segmented<MobilePane>
            block
            aria-label={locale === "en" ? "Workspace view" : "Chế độ soạn tin"}
            value={mobilePane}
            onChange={handleMobilePaneChange}
            options={
              job
                ? [
                    { value: "monitor", label: t.paneMonitorTab },
                    { value: "preview", label: t.panePreviewTab },
                    { value: "compose", label: t.paneComposeTab },
                  ]
                : [
                    { value: "compose", label: t.paneComposeTab },
                    { value: "preview", label: t.panePreviewTab },
                  ]
            }
          />
        </div>

        {/* Studio 2-Column Workspace */}
        <div className="grid grid-cols-1 items-start gap-4 xl:grid-cols-12">
          {/* Left Column: Compose Workspace */}
          <section
            className={`min-w-0 xl:col-span-7 rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-4 sm:p-5 ${
              mobilePane === "compose" ? "block" : "hidden xl:block"
            }`}
          >
            <h2 className="mb-3 text-base font-semibold text-foreground">
              {t.paneComposeTab}
            </h2>
            <div className="space-y-1.5 border-b border-[var(--border-subtle)] pb-4">
              <div className="flex items-center justify-between gap-2">
                <label
                  htmlFor="broadcast-subject-input"
                  className="text-[13px] font-medium text-text-secondary"
                >
                  {isTelegram ? t.subjectLabelTelegram : t.subjectLabelEmail}
                </label>
                <LiquidVariableMenu
                  onInsert={insertIntoSubject}
                  disabled={isLocked}
                  size="small"
                />
              </div>

              <Form.Item
                name="subject"
                dependencies={["channel", "content"]}
                className="!mb-0"
                rules={[
                  {
                    required: true,
                    whitespace: true,
                    message: isTelegram
                      ? t.subjectRequiredTelegram
                      : t.subjectRequiredEmail,
                  },
                  {
                    validator: (_, value: string | undefined) => {
                      const subject = value ?? "";
                      if (isTelegram) {
                        if (subject.length > 500 || /[\r\n]/.test(subject)) {
                          return Promise.reject(
                            new Error(t.subjectTelegramNoNewline),
                          );
                        }
                        if (
                          telegramMessageLength(
                            subject,
                            form.getFieldValue("content") ?? "",
                          ) > TELEGRAM_MAX_MESSAGE_LENGTH
                        ) {
                          return Promise.reject(
                            new Error(t.telegramCombinedMaxError),
                          );
                        }
                      } else if (subject.length > 500) {
                        return Promise.reject(new Error(t.subjectMaxError));
                      }
                      return Promise.resolve();
                    },
                  },
                ]}
              >
                <input
                  id="broadcast-subject-input"
                  ref={subjectInputRef}
                  type="text"
                  maxLength={500}
                  disabled={isLocked}
                  placeholder={
                    isTelegram
                      ? t.subjectPlaceholderTelegram
                      : t.subjectPlaceholderEmail
                  }
                  onFocus={(event) => {
                    subjectSelectionRef.current = {
                      start:
                        event.currentTarget.selectionStart ??
                        event.currentTarget.value.length,
                      end:
                        event.currentTarget.selectionEnd ??
                        event.currentTarget.value.length,
                    };
                  }}
                  onClick={(event) => {
                    subjectSelectionRef.current = {
                      start:
                        event.currentTarget.selectionStart ??
                        event.currentTarget.value.length,
                      end:
                        event.currentTarget.selectionEnd ??
                        event.currentTarget.value.length,
                    };
                  }}
                  onKeyUp={(event) => {
                    subjectSelectionRef.current = {
                      start:
                        event.currentTarget.selectionStart ??
                        event.currentTarget.value.length,
                      end:
                        event.currentTarget.selectionEnd ??
                        event.currentTarget.value.length,
                    };
                  }}
                  onSelect={(event) => {
                    subjectSelectionRef.current = {
                      start:
                        event.currentTarget.selectionStart ??
                        event.currentTarget.value.length,
                      end:
                        event.currentTarget.selectionEnd ??
                        event.currentTarget.value.length,
                    };
                  }}
                  className="w-full rounded-lg border border-[var(--border-subtle)] bg-[var(--surface-card)] px-3 py-2 text-sm font-semibold text-[var(--foreground)] outline-none transition-colors placeholder:font-normal placeholder:text-[var(--text-secondary)]/70 focus:border-[#235c52] focus:ring-2 focus:ring-[#235c52]/15 disabled:cursor-not-allowed disabled:bg-[var(--surface-muted)] disabled:text-[var(--text-secondary)] dark:focus:border-[#34d399] dark:focus:ring-[#34d399]/20"
                />
              </Form.Item>
            </div>

            {/* Body Area */}
            <div className="pt-4 space-y-3">
              {!isTelegram ? (
                <>
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span className="text-sm font-semibold">{locale === "en" ? "Email body" : "Nội dung email"}</span>
                    <Segmented<EmailEditorMode>
                      value={emailMode}
                      disabled={isLocked}
                      onChange={handleEmailModeChange}
                      options={[
                        { value: "visual", label: t.modeVisual },
                        { value: "html", label: t.modeHtml },
                      ]}
                    />
                  </div>

                  {emailMode === "visual" && (
                    <EmailVisualEditor
                      draft={visualDraft}
                      preset={emailPreset}
                      disabled={isLocked}
                      headingError={visualErrors.heading}
                      bodyError={visualErrors.body}
                      ctaError={visualErrors.cta}
                      onChangeDraft={handleVisualDraftChange}
                      onChangePreset={handlePresetChange}
                    />
                  )}

                  <Form.Item
                    name="content"
                    hidden={emailMode === "visual"}
                    dependencies={["channel", "subject"]}
                    className="!mb-0"
                    rules={[
                      {
                        required: true,
                        whitespace: true,
                        message: t.emailContentRequiredError,
                      },
                      {
                        validator: (_, value: string | undefined) =>
                          (value ?? "").length <= 500_000
                            ? Promise.resolve()
                            : Promise.reject(new Error(t.emailContentMaxError)),
                      },
                    ]}
                  >
                    <LiquidHtmlEditor
                      disabled={isLocked}
                      onChange={() => {
                        if (emailMode === "html") setHtmlCustomized(true);
                      }}
                    />
                  </Form.Item>
                </>
              ) : (
                <div className="space-y-2">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <label
                      htmlFor="broadcast-telegram-body"
                      className="text-xs font-semibold text-[var(--foreground)]"
                    >
                      {t.telegramContentLabel}
                    </label>
                    <div className="flex items-center gap-2.5">
                      <span
                        className={`font-mono text-xs font-semibold tabular-nums ${
                          tgTotalChars > TELEGRAM_MAX_MESSAGE_LENGTH
                            ? "text-rose-500"
                            : tgTotalChars > 3600
                              ? "text-amber-500"
                              : "text-[var(--text-secondary)]"
                        }`}
                      >
                        {tgTotalChars.toLocaleString(
                          locale === "en" ? "en-US" : "vi-VN",
                        )}{" "}
                        /{" "}
                        {TELEGRAM_MAX_MESSAGE_LENGTH.toLocaleString(
                          locale === "en" ? "en-US" : "vi-VN",
                        )}
                      </span>
                      <LiquidVariableMenu
                        onInsert={insertIntoTelegramBody}
                        disabled={isLocked}
                        size="small"
                      />
                    </div>
                  </div>

                  <Form.Item
                    name="content"
                    dependencies={["channel", "subject"]}
                    className="!mb-0"
                    rules={[
                      {
                        required: true,
                        whitespace: true,
                        message: t.telegramContentRequiredError,
                      },
                      {
                        validator: (_, value: string | undefined) =>
                          telegramMessageLength(
                            form.getFieldValue("subject") ?? "",
                            value ?? "",
                          ) <= TELEGRAM_MAX_MESSAGE_LENGTH
                            ? Promise.resolve()
                            : Promise.reject(
                                new Error(t.telegramCombinedMaxError),
                              ),
                      },
                    ]}
                  >
                    <textarea
                      id="broadcast-telegram-body"
                      ref={telegramBodyRef}
                      rows={12}
                      disabled={isLocked}
                      placeholder={t.telegramContentPlaceholder}
                      onFocus={(event) => {
                        telegramSelectionRef.current = {
                          start:
                            event.currentTarget.selectionStart ??
                            event.currentTarget.value.length,
                          end:
                            event.currentTarget.selectionEnd ??
                            event.currentTarget.value.length,
                        };
                      }}
                      onClick={(event) => {
                        telegramSelectionRef.current = {
                          start:
                            event.currentTarget.selectionStart ??
                            event.currentTarget.value.length,
                          end:
                            event.currentTarget.selectionEnd ??
                            event.currentTarget.value.length,
                        };
                      }}
                      onKeyUp={(event) => {
                        telegramSelectionRef.current = {
                          start:
                            event.currentTarget.selectionStart ??
                            event.currentTarget.value.length,
                          end:
                            event.currentTarget.selectionEnd ??
                            event.currentTarget.value.length,
                        };
                      }}
                      onSelect={(event) => {
                        telegramSelectionRef.current = {
                          start:
                            event.currentTarget.selectionStart ??
                            event.currentTarget.value.length,
                          end:
                            event.currentTarget.selectionEnd ??
                            event.currentTarget.value.length,
                        };
                      }}
                      className="w-full rounded-lg border border-[var(--border-subtle)] bg-[var(--surface-card)] p-3 font-mono text-sm leading-relaxed text-[var(--foreground)] outline-none transition-colors placeholder:font-sans placeholder:text-[var(--text-secondary)]/70 focus:border-[#235c52] focus:ring-2 focus:ring-[#235c52]/15 disabled:cursor-not-allowed disabled:bg-[var(--surface-muted)] disabled:text-[var(--text-secondary)] dark:focus:border-[#34d399] dark:focus:ring-[#34d399]/20"
                    />
                  </Form.Item>
                  <p className="mt-2 text-[13px] leading-relaxed text-text-secondary">
                    {locale === "vi"
                      ? "Để ghi nhận phản hồi, người nhận cần chọn Trả lời trên chính bản tin này. Tin nhắn mới gửi riêng cho bot không được tính."
                      : "Recipients must reply to this specific broadcast. Standalone messages to the bot do not count as feedback."}
                  </p>
                </div>
              )}
            </div>
          </section>

          {/* Right Column: Live Preview OR Live Job Monitor */}
          <div
            className={`min-w-0 xl:col-span-5 xl:sticky xl:top-20 ${
              mobilePane === "preview" || mobilePane === "monitor"
                ? "block"
                : "hidden xl:block"
            }`}
          >
            {job && rightPaneView === "monitor" ? (
              <BroadcastJobMonitor
                job={job}
                channel={watchedChannel}
                submittedRecipientTotal={submittedRecipientTotal}
                realtimeError={realtimeError}
                canViewHistory={canViewHistory}
                onRefresh={() => void refreshJob()}
                onEditAsNew={handleEditAsNew}
                onResetTemplate={handleResetTemplate}
                onShowPreview={() => handlePostSubmitViewChange("preview")}
              />
            ) : (
              <div className="space-y-3">
                {job && (
                  <div className="hidden xl:flex justify-end">
                    <Segmented<"monitor" | "preview">
                      size="small"
                      value={rightPaneView}
                      onChange={handlePostSubmitViewChange}
                      options={[
                        { value: "monitor", label: t.paneMonitorTab },
                        { value: "preview", label: t.panePreviewTab },
                      ]}
                    />
                  </div>
                )}
                <BroadcastPreviewPane
                  channel={watchedChannel}
                  preview={preview}
                  loading={previewLoading}
                  errorMessage={previewError}
                  isSample={resolvedPreviewTarget.isSample}
                  sampleAddress={resolvedPreviewTarget.address}
                  selectedRecipients={selectedRecipients}
                  knownRecipients={knownRecipients}
                  previewRecipientAddress={previewRecipientAddress}
                  viewport={previewViewport}
                  onViewportChange={setPreviewViewport}
                  onPreviewRecipientChange={setPreviewRecipientAddress}
                  onRefresh={handleManualPreviewRefresh}
                />
              </div>
            )}
          </div>
        </div>
      </Form>

      <RecipientPickerDrawer
        open={drawerOpen}
        channel={watchedChannel}
        selectedRecipients={selectedRecipients}
        knownRecipients={knownRecipients}
        canReadSubscribers={canReadSubscribers}
        onClose={() => setDrawerOpen(false)}
        onApply={(nextRecipients, nextKnown) => {
          setKnownRecipients(nextKnown);
          form.setFieldValue("recipients", nextRecipients);
        }}
      />
    </div>
  );
}
