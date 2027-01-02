"use client";

import type { ReactNode } from "react";
import Link from "next/link";
import { ArrowLeftOutlined, ArrowRightOutlined } from "@ant-design/icons";
import { PublicFooter } from "@/components/public/PublicFooter";
import { PublicHeader } from "@/components/public/PublicHeader";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { useLanguage } from "@/contexts/LanguageContext";
import { useAuthSession } from "@/hooks/useAuthSession";
import { DeleteAccountSection } from "./DeleteAccountSection";
import { EmailSection } from "./EmailSection";
import { NewsletterSection } from "./NewsletterSection";
import { PasswordSection } from "./PasswordSection";
import { TwoFactorSection } from "./TwoFactorSection";

export const primaryButton = "inline-flex min-h-11 cursor-pointer items-center justify-center gap-2 rounded-xl bg-primary! px-5 text-sm font-semibold text-white! transition-colors hover:bg-(--primary-hover)! disabled:cursor-wait disabled:opacity-60";
export const quietButton = "inline-flex min-h-11 cursor-pointer items-center justify-center gap-2 rounded-xl border border-(--border-subtle) px-5 text-sm font-semibold hover:bg-(--surface-muted) disabled:cursor-wait disabled:opacity-60";
export const dangerButton = "inline-flex min-h-11 cursor-pointer items-center justify-center gap-2 rounded-xl border border-red-700 px-5 text-sm font-semibold text-red-700 transition-colors hover:bg-red-50 disabled:cursor-wait disabled:opacity-60 dark:border-red-300 dark:text-red-300 dark:hover:bg-red-950/40";

export function AccountSection({ id, title, description, children, danger }: {
  id: string;
  title: string;
  description: ReactNode;
  children?: ReactNode;
  danger?: boolean;
}) {
  return (
    <section aria-labelledby={id} className={`min-w-0 rounded-3xl border bg-(--surface-card) p-5 shadow-2xs sm:p-8 ${danger ? "border-red-300 dark:border-red-900" : "border-(--border-subtle)"}`}>
      <h2 id={id} className="text-xl font-bold tracking-tight">{title}</h2>
      <div className="mt-2 text-[15px] leading-relaxed wrap-anywhere text-text-secondary">{description}</div>
      {children && <div className="mt-5">{children}</div>}
    </section>
  );
}

export function AccountSecurity() {
  const session = useAuthSession();
  const { dict, locale } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const title = t("Bảo mật và tài khoản", "Security and account");
  return (
    <div className="flex min-h-screen flex-col bg-background text-foreground">
      <PublicHeader />
      <main className="mx-auto w-full max-w-3xl flex-1 px-4 pt-5 pb-14 sm:px-6 sm:pt-8">
        <Link href="/ca-nhan" className="inline-flex min-h-11 items-center gap-2 text-sm font-medium text-text-secondary! hover:text-primary-ink!">
          <ArrowLeftOutlined aria-hidden />{dict.nav.profile}
        </Link>
        <h1 className="mt-2 text-[28px] font-bold tracking-tight sm:text-4xl">{title}</h1>
        {session.isSessionLoading || session.error
          ? <PublicRequestState loading={session.isSessionLoading} error={session.error} onRetry={() => void session.mutate().catch(() => undefined)} />
          : session.user ? (
            <div key={session.user.id} className="mt-6 space-y-5">
              <EmailSection user={session.user} refresh={() => session.mutate()} />
              <PasswordSection email={session.user.email ?? session.user.username} />
              <TwoFactorSection />
              <NewsletterSection user={session.user} />
              <DeleteAccountSection username={session.user.username} />
            </div>
          ) : (
            <section className="mt-6 rounded-3xl bg-(--primary-light) px-6 py-10 text-center">
              <p className="text-text-secondary">{t("Đăng nhập để đổi mật khẩu và quản lý tài khoản của bạn.", "Sign in to change your password and manage your account.")}</p>
              <Link href="/login?returnUrl=%2Fca-nhan%2Fbao-mat" className={`${primaryButton} mt-5`}>{dict.nav.login}<ArrowRightOutlined aria-hidden /></Link>
            </section>
          )}
      </main>
      <PublicFooter />
    </div>
  );
}
