"use client";

import React, { useId, useState } from "react";
import { MailOutlined, CheckCircleFilled, SafetyOutlined } from "@ant-design/icons";
import { getApiErrorMessage } from "@/libs/api";
import { subscribeNewsletter } from "@/services/notificationService";
import { useSiteSettings } from "@/services/settingsService";
import { useLanguage } from "@/contexts/LanguageContext";

interface NewsletterWidgetProps {
  className?: string;
}

export const NewsletterWidget: React.FC<NewsletterWidgetProps> = ({ className = "" }) => {
  const { siteName } = useSiteSettings();
  const { dict, locale } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const errorId = useId();
  const [email, setEmail] = useState("");
  const [done, setDone] = useState("");
  const [error, setError] = useState("");
  const [submitting, setSubmitting] = useState(false);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    const normalizedEmail = email.trim();
    if (!normalizedEmail || !normalizedEmail.includes("@")) {
      setError(dict.widgets.invalidEmail);
      return;
    }

    setSubmitting(true);
    setError("");
    try {
      const result = await subscribeNewsletter(normalizedEmail);
      setDone(result.confirmationSent
        ? t(`Đã gửi email xác nhận tới ${normalizedEmail}. Hãy mở email và bấm liên kết để hoàn tất đăng ký.`,
          `We sent a confirmation to ${normalizedEmail}. Open it and follow the link to finish.`)
        : result.alreadySubscribed ? dict.widgets.newsletterAlready : dict.widgets.newsletterThanks);
      setEmail("");
    } catch (error) {
      setError(getApiErrorMessage(error, dict.widgets.subscribeFailed));
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div
      className={`relative bg-white dark:bg-[#131922] rounded-2xl p-5 border border-[#e6e9e7] dark:border-[#1e2836] shadow-2xs overflow-hidden ${className}`}
    >
      {/* Decorative leaf branch in top right matching mockup */}
      <div className="absolute top-2 right-2 pointer-events-none opacity-40 dark:opacity-20">
        <svg width="68" height="68" viewBox="0 0 100 100" fill="none" xmlns="http://www.w3.org/2000/svg">
          <path
            d="M85 15C60 20 40 40 30 75M85 15C80 35 65 45 45 50M85 15C65 15 50 25 45 35M65 30C50 35 40 45 35 60"
            stroke="#235c52"
            strokeWidth="3"
            strokeLinecap="round"
          />
          <circle cx="85" cy="15" r="4" fill="#34d399" />
          <ellipse cx="65" cy="22" rx="6" ry="3" transform="rotate(-30 65 22)" fill="#34d399" opacity="0.6" />
          <ellipse cx="48" cy="42" rx="7" ry="4" transform="rotate(-45 48 42)" fill="#34d399" opacity="0.6" />
        </svg>
      </div>

      <div className="relative z-10">
        {/* Title & Icon */}
        <div className="flex items-center gap-2 mb-2">
          <div className="w-6 h-6 rounded-md bg-[#eef5f3] dark:bg-[#17202c] text-[#235c52] dark:text-[#34d399] flex items-center justify-center">
            <MailOutlined className="text-sm" />
          </div>
          <h4 className="font-bold text-base text-slate-900 dark:text-white m-0">
            {dict.widgets.newsletterTitle}
          </h4>
        </div>

        {/* Subtitle */}
        <p className="text-sm text-text-secondary leading-relaxed mb-4">
          {dict.widgets.newsletterDesc} {siteName}.
        </p>

        {done ? (
          <div role="status" className="flex items-start gap-2 p-3 bg-[#eef5f3] dark:bg-[#17202c] rounded-xl text-[#235c52] dark:text-[#34d399] text-sm leading-relaxed font-medium wrap-anywhere">
            <CheckCircleFilled aria-hidden className="mt-1 text-sm" />
            <span className="min-w-0">{done}</span>
          </div>
        ) : (
          <form onSubmit={handleSubmit} className="space-y-2.5">
            <input
              type="email"
              aria-label={dict.widgets.newsletterPlaceholder}
              placeholder={dict.widgets.newsletterPlaceholder}
              value={email}
              onChange={(e) => { setEmail(e.target.value); setError(""); }}
              aria-invalid={!!error || undefined}
              aria-describedby={error ? errorId : undefined}
              disabled={submitting}
              autoComplete="email"
              className="min-h-11 w-full rounded-xl border border-(--border-subtle) bg-(--surface-card) px-3.5 py-2.5 text-base text-foreground placeholder:text-text-secondary focus-visible:outline-primary-ink sm:text-sm"
              required
            />
            {error && <p id={errorId} role="alert" className="text-sm font-medium text-red-700 dark:text-red-300">{error}</p>}
            <button
              type="submit"
              disabled={submitting}
              className="min-h-11 w-full py-2.5 px-4 rounded-xl bg-primary hover:bg-(--primary-hover) active:bg-(--primary-active) text-white text-sm font-semibold shadow-xs transition-colors cursor-pointer text-center disabled:cursor-not-allowed disabled:opacity-60"
            >
              {submitting ? dict.widgets.newsletterSubmitting : dict.widgets.newsletterBtn}
            </button>
          </form>
        )}

        {/* Privacy note */}
        <div className="mt-3 flex items-center gap-1.5 text-xs text-text-secondary">
          <SafetyOutlined aria-hidden />
          <span>{dict.widgets.newsletterPrivacy}</span>
        </div>
      </div>
    </div>
  );
};
