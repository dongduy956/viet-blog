"use client";

import { Suspense, useState } from "react";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { CheckCircleOutlined, MailOutlined, WarningOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { PublicFooter } from "./PublicFooter";
import { PublicHeader } from "./PublicHeader";

type Text = readonly [vi: string, en: string];

interface LinkAction {
  title: Text;
  intro: Text;
  button: Text;
  doneTitle: Text;
  done: Text;
  failed: Text;
  next: { href: string; label: Text };
  run: (token: string) => Promise<unknown>;
}

/**
 * A page that a link in an e-mail opens. Mail programs open links to check them,
 * so nothing happens before the person presses the button.
 */
export function LinkActionPage(props: LinkAction) {
  return (
    <div className="flex min-h-screen flex-col bg-background text-foreground">
      <PublicHeader />
      <main className="mx-auto flex w-full max-w-xl flex-1 flex-col justify-center px-4 py-12 sm:px-6">
        <Suspense><LinkActionContent {...props} /></Suspense>
      </main>
      <PublicFooter />
    </div>
  );
}

function LinkActionContent({ title, intro, button, doneTitle, done, failed, next, run }: LinkAction) {
  const { locale, dict } = useLanguage();
  const t = (text: Text) => text[locale === "en" ? 1 : 0];
  const token = useSearchParams().get("token")?.trim() ?? "";
  const [state, setState] = useState<"ready" | "running" | "done" | "failed">("ready");
  const broken = !token || state === "failed";
  const Icon = state === "done" ? CheckCircleOutlined : broken ? WarningOutlined : MailOutlined;
  const action = "inline-flex min-h-11 cursor-pointer items-center justify-center rounded-full bg-primary! px-6 text-sm font-semibold text-white! hover:bg-(--primary-hover)! disabled:cursor-progress disabled:opacity-60";

  async function start() {
    setState("running");
    try {
      await run(token);
      setState("done");
    } catch {
      setState("failed");
    }
  }

  return (
    <section className="rounded-3xl border border-(--border-subtle) bg-(--surface-card) px-6 py-10 text-center sm:px-10">
      <span aria-hidden className="mx-auto grid size-14 place-items-center rounded-2xl bg-(--primary-light) text-2xl text-primary-ink"><Icon /></span>
      <h1 className="mt-5 text-2xl font-bold tracking-tight text-balance">{t(state === "done" ? doneTitle : title)}</h1>
      <p role={state === "done" ? "status" : broken ? "alert" : undefined} className="mt-3 leading-relaxed text-text-secondary">
        {t(state === "done" ? done : broken ? failed : intro)}
      </p>
      <div className="mt-7 flex flex-wrap justify-center gap-3">
        {state === "done" || !token ? <Link href={next.href} className={action}>{t(next.label)}</Link> : (
          <button type="button" disabled={state === "running"} onClick={() => void start()} className={action}>
            {state === "running" ? dict.auth.processing : state === "failed" ? dict.common.retry : t(button)}
          </button>
        )}
      </div>
    </section>
  );
}
