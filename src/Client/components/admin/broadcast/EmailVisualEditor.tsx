"use client";

import { useRef } from "react";
import { Select } from "antd";
import { useLanguage } from "@/contexts/LanguageContext";
import {
  insertAtCursor,
  type EmailPresetId,
  type EmailVisualDraft,
} from "./emailTemplates";
import { LiquidVariableMenu } from "./LiquidVariableMenu";

type EditableFieldKey = "eyebrow" | "heading" | "body" | "footerNote";

interface EmailVisualEditorProps {
  draft: EmailVisualDraft;
  preset: EmailPresetId;
  disabled?: boolean;
  headingError?: string;
  bodyError?: string;
  ctaError?: string;
  onChangeDraft: (next: EmailVisualDraft) => void;
  onChangePreset: (next: EmailPresetId) => void;
}

export function EmailVisualEditor({
  draft,
  preset,
  disabled = false,
  headingError,
  bodyError,
  ctaError,
  onChangeDraft,
  onChangePreset,
}: EmailVisualEditorProps) {
  const { dict } = useLanguage();
  const t = dict.broadcastCompose;

  const activeFieldRef = useRef<EditableFieldKey>("body");
  const selectionRef = useRef<{ start: number; end: number } | null>(null);
  const eyebrowRef = useRef<HTMLInputElement>(null);
  const headingRef = useRef<HTMLInputElement>(null);
  const bodyRef = useRef<HTMLTextAreaElement>(null);
  const footerRef = useRef<HTMLInputElement>(null);

  const trackSelection = (
    field: EditableFieldKey,
    element: HTMLInputElement | HTMLTextAreaElement,
  ) => {
    activeFieldRef.current = field;
    selectionRef.current = {
      start: element.selectionStart ?? element.value.length,
      end: element.selectionEnd ?? element.value.length,
    };
  };

  const handleInsertSnippet = (snippet: string) => {
    if (disabled) return;
    const field = activeFieldRef.current;
    const { nextValue, nextCaret } = insertAtCursor(
      draft[field],
      snippet,
      selectionRef.current?.start,
      selectionRef.current?.end,
    );

    onChangeDraft({ ...draft, [field]: nextValue });
    selectionRef.current = { start: nextCaret, end: nextCaret };

    const targetMap: Record<
      EditableFieldKey,
      HTMLInputElement | HTMLTextAreaElement | null
    > = {
      eyebrow: eyebrowRef.current,
      heading: headingRef.current,
      body: bodyRef.current,
      footerNote: footerRef.current,
    };

    window.requestAnimationFrame(() => {
      const element = targetMap[field];
      if (!element) return;
      element.focus();
      element.setSelectionRange(nextCaret, nextCaret);
    });
  };

  const fieldClassName =
    "w-full rounded-lg border border-[var(--border-subtle)] bg-[var(--surface-card)] px-3 py-2 text-[13px] text-[var(--foreground)] outline-none transition-colors placeholder:text-[var(--text-secondary)]/70 focus:border-[#235c52] focus:ring-2 focus:ring-[#235c52]/15 disabled:cursor-not-allowed disabled:bg-[var(--surface-muted)] disabled:text-[var(--text-secondary)] dark:focus:border-[#34d399] dark:focus:ring-[#34d399]/20";

  return (
    <div className="space-y-4">
      {/* Preset & Liquid Toolbar */}
      <div className="flex flex-wrap items-center justify-between gap-2.5 rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-muted)] px-3 py-2.5">
        <div className="flex flex-wrap items-center gap-2">
          <span className="text-xs font-semibold text-[var(--foreground)]">
            {t.presetLabel}:
          </span>
          <Select<EmailPresetId>
            aria-label={t.presetLabel}
            value={preset}
            disabled={disabled}
            onChange={onChangePreset}
            className="min-w-44 max-sm:w-full"
            options={[
              { value: "standard", label: t.presetStandard },
              { value: "announcement", label: t.presetAnnouncement },
              { value: "digest", label: t.presetDigest },
            ]}
          />
        </div>

        <LiquidVariableMenu
          onInsert={handleInsertSnippet}
          disabled={disabled}
          size="small"
        />
      </div>

      <p className="text-[13px] leading-relaxed text-text-secondary">{t.visualHint}</p>

      {/* Eyebrow & Heading */}
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
        <div className="space-y-1.5">
          <label
            htmlFor="broadcast-visual-eyebrow"
            className="block text-xs font-semibold text-[var(--foreground)]"
          >
            {t.eyebrowLabel}
          </label>
          <input
            id="broadcast-visual-eyebrow"
            ref={eyebrowRef}
            type="text"
            disabled={disabled}
            value={draft.eyebrow}
            placeholder={t.eyebrowPlaceholder}
            onFocus={(event) => trackSelection("eyebrow", event.currentTarget)}
            onClick={(event) => trackSelection("eyebrow", event.currentTarget)}
            onKeyUp={(event) => trackSelection("eyebrow", event.currentTarget)}
            onSelect={(event) => trackSelection("eyebrow", event.currentTarget)}
            onChange={(event) => {
              trackSelection("eyebrow", event.currentTarget);
              onChangeDraft({ ...draft, eyebrow: event.target.value });
            }}
            className={fieldClassName}
          />
        </div>

        <div className="space-y-1.5 sm:col-span-2">
          <label
            htmlFor="broadcast-visual-heading"
            className="block text-xs font-semibold text-[var(--foreground)]"
          >
            {t.headingLabel}
          </label>
          <input
            id="broadcast-visual-heading"
            ref={headingRef}
            type="text"
            disabled={disabled}
            value={draft.heading}
            placeholder={t.headingPlaceholder}
            onFocus={(event) => trackSelection("heading", event.currentTarget)}
            onClick={(event) => trackSelection("heading", event.currentTarget)}
            onKeyUp={(event) => trackSelection("heading", event.currentTarget)}
            onSelect={(event) => trackSelection("heading", event.currentTarget)}
            onChange={(event) => {
              trackSelection("heading", event.currentTarget);
              onChangeDraft({ ...draft, heading: event.target.value });
            }}
            className={`${fieldClassName} ${
              headingError ? "!border-rose-500 focus:!ring-rose-500/20" : ""
            }`}
          />
          {headingError && (
            <p className="m-0 text-xs text-rose-500" role="alert">
              {headingError}
            </p>
          )}
        </div>
      </div>

      {/* Main Message Body */}
      <div className="space-y-1.5">
        <label
          htmlFor="broadcast-visual-body"
          className="block text-xs font-semibold text-[var(--foreground)]"
        >
          {t.bodyLabel}
        </label>
        <textarea
          id="broadcast-visual-body"
          ref={bodyRef}
          rows={7}
          disabled={disabled}
          value={draft.body}
          placeholder={t.bodyPlaceholder}
          onFocus={(event) => trackSelection("body", event.currentTarget)}
          onClick={(event) => trackSelection("body", event.currentTarget)}
          onKeyUp={(event) => trackSelection("body", event.currentTarget)}
          onSelect={(event) => trackSelection("body", event.currentTarget)}
          onChange={(event) => {
            trackSelection("body", event.currentTarget);
            onChangeDraft({ ...draft, body: event.target.value });
          }}
          className={`${fieldClassName} min-h-[170px] leading-relaxed ${
            bodyError ? "!border-rose-500 focus:!ring-rose-500/20" : ""
          }`}
        />
        {bodyError && (
          <p className="m-0 text-xs text-rose-500" role="alert">
            {bodyError}
          </p>
        )}
      </div>

      {/* Optional CTA */}
      <div className="space-y-1.5">
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-5">
          <div className="space-y-1.5 sm:col-span-2">
            <label
              htmlFor="broadcast-visual-cta-label"
              className="block text-xs font-semibold text-[var(--foreground)]"
            >
              {t.ctaLabelField}
            </label>
            <input
              id="broadcast-visual-cta-label"
              type="text"
              disabled={disabled}
              value={draft.ctaLabel}
              placeholder={t.ctaLabelPlaceholder}
              onChange={(event) =>
                onChangeDraft({ ...draft, ctaLabel: event.target.value })
              }
              className={`${fieldClassName} ${
                ctaError ? "!border-rose-500 focus:!ring-rose-500/20" : ""
              }`}
            />
          </div>

          <div className="space-y-1.5 sm:col-span-3">
            <label
              htmlFor="broadcast-visual-cta-url"
              className="block text-xs font-semibold text-[var(--foreground)]"
            >
              {t.ctaUrlField}
            </label>
            <input
              id="broadcast-visual-cta-url"
              type="url"
              disabled={disabled}
              value={draft.ctaUrl}
              placeholder={t.ctaUrlPlaceholder}
              onChange={(event) =>
                onChangeDraft({ ...draft, ctaUrl: event.target.value })
              }
              className={`${fieldClassName} ${
                ctaError ? "!border-rose-500 focus:!ring-rose-500/20" : ""
              }`}
            />
          </div>
        </div>
        {ctaError && (
          <p className="m-0 text-xs text-rose-500" role="alert">
            {ctaError}
          </p>
        )}
      </div>

      {/* Optional Footer Note */}
      <div className="space-y-1.5">
        <label
          htmlFor="broadcast-visual-footer"
          className="block text-xs font-semibold text-[var(--foreground)]"
        >
          {t.footerLabel}
        </label>
        <input
          id="broadcast-visual-footer"
          ref={footerRef}
          type="text"
          disabled={disabled}
          value={draft.footerNote}
          placeholder={t.footerPlaceholder}
          onFocus={(event) => trackSelection("footerNote", event.currentTarget)}
          onClick={(event) => trackSelection("footerNote", event.currentTarget)}
          onKeyUp={(event) => trackSelection("footerNote", event.currentTarget)}
          onSelect={(event) => trackSelection("footerNote", event.currentTarget)}
          onChange={(event) => {
            trackSelection("footerNote", event.currentTarget);
            onChangeDraft({ ...draft, footerNote: event.target.value });
          }}
          className={fieldClassName}
        />
      </div>
    </div>
  );
}
