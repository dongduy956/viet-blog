"use client";

import Link from "next/link";
import { App } from "antd";
import {
  ArrowRightOutlined,
  CopyOutlined,
  CustomerServiceOutlined,
  EditOutlined,
  MailOutlined,
  QuestionCircleOutlined,
  SafetyCertificateOutlined,
} from "@ant-design/icons";
import { PublicHeader } from "@/components/public/PublicHeader";
import { PublicFooter } from "@/components/public/PublicFooter";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { useLanguage } from "@/contexts/LanguageContext";
import { useSiteSettings } from "@/services/settingsService";

export default function ContactPage() {
  const { siteName, contactEmail, editorialEmail, securityEmail, query } = useSiteSettings();
  const { dict } = useLanguage();
  const { message } = App.useApp();
  const labels = dict.contactPage;
  const channels = [
    {
      title: labels.support,
      description: labels.supportDescription,
      email: contactEmail,
      Icon: CustomerServiceOutlined,
      color: "bg-(--primary-light) text-primary-ink",
    },
    {
      title: labels.editorial,
      description: labels.editorialDescription,
      email: editorialEmail,
      Icon: EditOutlined,
      color: "bg-amber-50 text-amber-800 dark:bg-amber-400/10 dark:text-amber-300",
    },
    {
      title: labels.security,
      description: labels.securityDescription,
      email: securityEmail,
      Icon: SafetyCertificateOutlined,
      color: "bg-sky-50 text-sky-800 dark:bg-sky-400/10 dark:text-sky-300",
    },
  ];

  async function copyAddress(email: string) {
    try {
      await navigator.clipboard.writeText(email);
      message.success(labels.copied);
    } catch {
      message.error(labels.copyError);
    }
  }

  return (
    <div className="flex min-h-screen flex-col bg-background text-foreground">
      <PublicHeader />
      <main className="mx-auto w-full max-w-7xl flex-1 space-y-5 px-4 pt-5 pb-12 sm:space-y-7 sm:px-6 sm:pt-8 sm:pb-16">
        <header className="relative isolate overflow-hidden rounded-3xl border border-primary/10 bg-(--primary-light) px-5 pt-6 sm:px-8 md:flex md:min-h-56 md:items-center md:py-8 lg:min-h-64 lg:px-10 dark:bg-[#142b2b]">
          <div className="md:w-[56%]">
            <h1 className="text-[28px] leading-tight font-bold tracking-tight text-balance wrap-anywhere text-[#153f38] sm:text-4xl lg:text-[42px] dark:text-white">
              {labels.title} {siteName}
            </h1>
            <p className="mt-3 max-w-xl text-[15px] leading-relaxed text-pretty text-text-secondary sm:text-base lg:text-[17px] dark:text-slate-300">
              {labels.intro}
            </p>
          </div>
          <div aria-hidden className="mx-auto mt-1 h-32 bg-[url('/images/contact-letter.svg')] bg-contain bg-center bg-no-repeat sm:h-40 md:absolute md:inset-y-0 md:right-4 md:mt-0 md:h-auto md:w-[43%] lg:right-8 dark:brightness-90" />
        </header>

        {query.error && !query.data ? (
          <PublicRequestState error={query.error} onRetry={() => void query.mutate().catch(() => undefined)} />
        ) : (
          <div className="grid gap-4 sm:gap-5 lg:grid-cols-3 lg:gap-6">
            {channels.map(({ title, description, email, Icon, color }) => (
              <section key={title} className="flex min-w-0 flex-col rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-5 pb-4 shadow-2xs sm:px-6 sm:pt-6 lg:pb-5 xl:px-7 xl:pt-7">
                <div className="flex items-center gap-3 lg:flex-col lg:items-start lg:gap-5">
                  <span className={`grid size-11 shrink-0 place-items-center rounded-2xl text-2xl lg:size-13 lg:text-[26px] ${color}`}>
                    <Icon aria-hidden />
                  </span>
                  <h2 className="text-lg leading-snug font-bold tracking-tight sm:text-xl lg:text-[22px]">{title}</h2>
                </div>
                <p className="mt-3 mb-4 text-[15px] leading-relaxed text-text-secondary lg:mb-6">{description}</p>
                <div className="mt-auto flex min-h-[57px] items-center justify-between gap-2 border-t border-(--border-subtle) pt-3">
                  {!query.data ? (
                    <span role="status" className="h-5 w-2/3 rounded-full bg-(--surface-muted) motion-safe:animate-pulse">
                      <span className="sr-only">{dict.common.loadingData}</span>
                    </span>
                  ) : (
                    <>
                      <a href={`mailto:${email}`} aria-label={`${labels.write} ${email}`}
                        className="inline-flex min-h-11 min-w-0 items-center gap-2 rounded-lg text-[15px] font-semibold text-primary-ink! underline-offset-4 hover:underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-ink">
                        <MailOutlined aria-hidden className="shrink-0 text-lg" />
                        <span className="wrap-anywhere select-all">{email}</span>
                      </a>
                      <button type="button" aria-label={`${labels.copy} ${email}`} title={labels.copy} onClick={() => copyAddress(email)}
                        className="grid size-11 shrink-0 cursor-pointer place-items-center rounded-xl text-lg text-text-secondary transition-colors hover:bg-(--primary-light) hover:text-primary-ink focus-visible:outline-2 focus-visible:outline-primary-ink active:bg-(--surface-muted)">
                        <CopyOutlined aria-hidden />
                      </button>
                    </>
                  )}
                </div>
              </section>
            ))}
          </div>
        )}

        <aside className="flex flex-col gap-4 rounded-2xl border border-(--border-subtle) bg-(--surface-muted) p-5 sm:flex-row sm:items-center sm:justify-between sm:gap-6 sm:p-6 lg:px-8">
          <div className="flex items-start gap-3 sm:items-center sm:gap-4">
            <QuestionCircleOutlined aria-hidden className="mt-1 shrink-0 text-xl text-primary-ink sm:mt-0 sm:text-[26px]" />
            <div>
              <h2 className="text-lg font-bold tracking-tight">{labels.faqTitle}</h2>
              <p className="mt-1 text-sm leading-relaxed text-text-secondary sm:text-[15px]">{labels.faqIntro}</p>
            </div>
          </div>
          <Link href="/faq" className="inline-flex min-h-11 shrink-0 items-center justify-center gap-2.5 rounded-full bg-primary! px-5 text-sm font-semibold text-white! transition-colors hover:bg-(--primary-hover)! focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-ink">
            {labels.faqLink}<ArrowRightOutlined aria-hidden />
          </Link>
        </aside>
      </main>
      <PublicFooter />
    </div>
  );
}
