"use client";

import { type FormEvent, type ReactNode, useEffect, useRef, useState } from "react";
import Link from "next/link";
import {
  ClockCircleOutlined,
  DisconnectOutlined,
  EyeInvisibleOutlined,
  EyeOutlined,
  FileExcelOutlined,
  LockOutlined,
  PauseCircleOutlined,
  ReloadOutlined,
  SearchOutlined,
} from "@ant-design/icons";
import { PublicFooter } from "@/components/public/PublicFooter";
import { PublicHeader } from "@/components/public/PublicHeader";
import { useLanguage } from "@/contexts/LanguageContext";
import { publicApi } from "@/libs/api";
import type { ShortLinkPage } from "@/services/shortLink.server";

const ICONS: Record<ShortLinkPage, ReactNode> = {
  password: <LockOutlined />,
  not_found: <SearchOutlined />,
  disabled: <PauseCircleOutlined />,
  expired: <ClockCircleOutlined />,
  unavailable: <FileExcelOutlined />,
  error: <DisconnectOutlined />,
};

const primary = "inline-flex min-h-12 cursor-pointer items-center justify-center gap-2 rounded-xl bg-primary! px-5 text-sm font-bold text-white! hover:bg-(--primary-hover)! disabled:cursor-wait disabled:opacity-60";
const secondary = "inline-flex min-h-12 cursor-pointer items-center justify-center gap-2 rounded-xl border border-(--border-subtle) px-5 text-sm font-semibold text-text-secondary! hover:border-primary/40 hover:text-primary-ink!";

export function ShortLinkNotice({ code, state }: { code: string; state: ShortLinkPage }) {
  const { dict } = useLanguage();
  const text = dict.shortLinkPage;
  const titles: Record<ShortLinkPage, [string, string]> = {
    password: [text.passwordTitle, text.passwordText],
    not_found: [text.notFoundTitle, text.notFoundText],
    disabled: [text.disabledTitle, text.disabledText],
    expired: [text.expiredTitle, text.expiredText],
    unavailable: [text.unavailableTitle, text.unavailableText],
    error: [text.errorTitle, text.errorText],
  };
  const [title, description] = titles[state];

  return (
    <div className="flex min-h-screen flex-col bg-[#fafaf9] text-slate-900 dark:bg-[#0c1015] dark:text-slate-100">
      <PublicHeader />
      <main className="mx-auto flex w-full max-w-lg flex-1 flex-col justify-center px-4 py-12 sm:px-6">
        <section className="rounded-3xl border border-(--border-subtle) bg-(--surface-card) p-6 shadow-sm sm:p-9">
          <span aria-hidden className="grid size-12 place-items-center rounded-2xl bg-(--primary-light) text-xl text-primary-ink">{ICONS[state]}</span>
          <h1 className="mt-5 text-2xl font-bold tracking-tight sm:text-3xl">{title}</h1>
          <p className="mt-2 text-[15px] leading-7 text-text-secondary">{description}</p>
          {state === "password" ? <PasswordForm code={code} /> : (
            <div className="mt-7 flex flex-wrap gap-3">
              {state === "error" && (
                <button type="button" className={primary} onClick={() => window.location.reload()}>
                  <ReloadOutlined aria-hidden />{dict.common.retry}
                </button>
              )}
              <Link href="/" className={state === "error" ? secondary : primary}>{text.home}</Link>
              {state !== "error" && <Link href="/search" className={secondary}>{text.search}</Link>}
            </div>
          )}
        </section>
      </main>
      <PublicFooter />
    </div>
  );
}

function PasswordForm({ code }: { code: string }) {
  const { dict } = useLanguage();
  const text = dict.shortLinkPage;
  const input = useRef<HTMLInputElement>(null);
  const [password, setPassword] = useState("");
  const [visible, setVisible] = useState(false);
  const [busy, setBusy] = useState(false);
  const [target, setTarget] = useState("");
  const [problem, setProblem] = useState<"empty" | "wrong" | "locked" | "failed" | null>(null);
  const message = problem && { empty: text.passwordRequired, wrong: text.wrongPassword, locked: text.locked, failed: text.unlockFailed }[problem];

  // After a wrong password the field is enabled again only once React has rendered.
  useEffect(() => {
    if (problem === "wrong" && !busy) input.current?.focus();
  }, [busy, problem]);

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (busy) return;
    if (!password) {
      setProblem("empty");
      input.current?.focus();
      return;
    }
    setBusy(true);
    setProblem(null);
    try {
      const { data } = await publicApi.post<{ state: string; url?: string }>(
        `/api/short-links/${encodeURIComponent(code)}/unlock`,
        { password, referrer: document.referrer, userAgent: navigator.userAgent, host: window.location.host },
      );
      const address = data?.state === "redirect" && data.url ? new URL(data.url, window.location.origin) : null;
      if (address && /^https?:$/.test(address.protocol)) {
        // A file is downloaded without leaving this page, so the address stays within reach here.
        setTarget(address.href);
        // Replaces this page, so the back button does not ask for the password again.
        window.location.replace(address);
        return;
      }
      if (data?.state === "wrong_password") {
        setPassword("");
        setProblem("wrong");
      } else if (data?.state === "locked") {
        setProblem("locked");
      } else {
        // The link was turned off, expired or removed while this page was open.
        window.location.reload();
        return;
      }
    } catch {
      setProblem("failed");
    }
    setBusy(false);
  }

  return (
    <form onSubmit={submit} className="mt-6" autoComplete="off">
      <label htmlFor="short-link-password" className="text-sm font-semibold">{text.passwordLabel}</label>
      <div className="relative mt-2">
        <input ref={input} id="short-link-password" type={visible ? "text" : "password"} value={password} autoFocus
          onChange={(event) => {
            setPassword(event.target.value);
            setProblem(null);
          }} disabled={busy} maxLength={100} autoComplete="off"
          autoCapitalize="none" spellCheck={false} aria-required aria-invalid={problem === "wrong" || problem === "empty"}
          aria-describedby={message ? "short-link-problem" : undefined}
          className="h-12 w-full rounded-xl border border-(--border-subtle) bg-(--surface-muted) pr-12 pl-4 text-base outline-none focus:border-primary aria-invalid:border-red-500" />
        <button type="button" onClick={() => setVisible(!visible)} aria-pressed={visible}
          aria-label={visible ? text.hidePassword : text.showPassword} title={visible ? text.hidePassword : text.showPassword}
          className="absolute inset-y-0 right-0 grid w-12 cursor-pointer place-items-center rounded-r-xl text-text-secondary hover:text-primary-ink">
          {visible ? <EyeInvisibleOutlined aria-hidden /> : <EyeOutlined aria-hidden />}
        </button>
      </div>
      <p id="short-link-problem" role="alert" className="mt-2 text-sm leading-6 text-red-600 empty:hidden dark:text-red-400">{message}</p>
      <p role="status" className="mt-2 text-sm leading-6 text-text-secondary empty:hidden">{target && text.unlocked}</p>
      <div className="mt-5 flex flex-wrap gap-3">
        {target
          ? <a href={target} className={`${primary} flex-1`}>{text.open}</a>
          : <button type="submit" className={`${primary} flex-1`} disabled={busy}>{busy ? text.opening : text.open}</button>}
        <Link href="/" className={secondary}>{text.home}</Link>
      </div>
    </form>
  );
}
