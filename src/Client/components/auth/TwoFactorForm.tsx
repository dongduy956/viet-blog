"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { ArrowLeftOutlined, ArrowRightOutlined, LoadingOutlined } from "@ant-design/icons";
import { accountInput } from "@/components/public/PasswordField";
import { useLanguage } from "@/contexts/LanguageContext";
import { accountErrorText } from "@/libs/accountMessages";
import { cleanCode, enterTwoFactorCode } from "@/services/authService";

/** Second step of a sign-in, used by the page for readers and the page for staff. */
export function TwoFactorForm({ ticket, remember, onDone, onBack }: {
  ticket: string;
  remember: boolean;
  onDone: () => void;
  onBack: () => void;
}) {
  const { locale, dict } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const field = useRef<HTMLInputElement>(null);
  const [code, setCode] = useState("");
  const [recovery, setRecovery] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => field.current?.focus(), [recovery]);

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (busy) return;
    const value = cleanCode(code);
    if (recovery ? !value : !/^\d{6}$/.test(value)) {
      setError(recovery ? t("Hãy nhập một mã khôi phục.", "Enter a recovery code.") : t("Mã gồm đúng 6 chữ số.", "The code has exactly 6 digits."));
      field.current?.focus();
      return;
    }
    setBusy(true);
    setError("");
    try {
      await enterTwoFactorCode(ticket, value, remember);
      onDone();
    } catch (failure) {
      setError(accountErrorText(failure, locale, t("Không thể xác thực. Vui lòng thử lại.", "Could not check the code. Please try again.")));
      setBusy(false);
      field.current?.focus();
    }
  }

  return (
    <div>
      <h1 className="text-[26px] leading-tight font-bold tracking-tight">{t("Xác thực hai bước", "Two-step sign-in")}</h1>
      <p className="mt-2 text-[15px] leading-relaxed text-text-secondary">
        {recovery
          ? t("Nhập một trong các mã khôi phục bạn đã lưu. Mỗi mã chỉ dùng được một lần.", "Enter one of the recovery codes that you saved. Each code works once.")
          : t("Mở ứng dụng xác thực trên điện thoại và nhập mã 6 số đang hiển thị.", "Open the authenticator app on your phone and enter the 6-digit code.")}
      </p>
      <form noValidate onSubmit={submit} className="mt-6 space-y-4">
        <div>
          <label htmlFor="two-factor-code" className="text-sm font-semibold">{recovery ? t("Mã khôi phục", "Recovery code") : t("Mã xác thực", "Authentication code")}</label>
          <input id="two-factor-code" ref={field} value={code} readOnly={busy} spellCheck={false} autoCapitalize="none"
            inputMode={recovery ? "text" : "numeric"} autoComplete="one-time-code" aria-invalid={!!error || undefined}
            aria-describedby={error ? "two-factor-error" : undefined} onChange={event => { setCode(event.target.value); setError(""); }}
            className={`${accountInput} text-lg tracking-widest tabular-nums`} />
          {error && <p id="two-factor-error" role="alert" className="mt-2 text-sm font-medium wrap-anywhere text-red-700 dark:text-red-300">{error}</p>}
        </div>
        <button type="submit" disabled={busy} className="inline-flex min-h-12 w-full cursor-pointer items-center justify-center gap-2.5 rounded-xl bg-primary px-5 text-[15px] font-semibold text-white transition-colors hover:bg-(--primary-hover) disabled:cursor-wait disabled:opacity-70">
          {busy ? <><LoadingOutlined aria-hidden />{dict.auth.processing}</> : <>{t("Xác nhận", "Continue")}<ArrowRightOutlined aria-hidden /></>}
        </button>
      </form>
      <div className="mt-3 flex flex-wrap items-center justify-between gap-x-4">
        <button type="button" onClick={onBack} disabled={busy} className="inline-flex min-h-11 cursor-pointer items-center gap-2 text-sm font-semibold text-text-secondary hover:text-primary-ink">
          <ArrowLeftOutlined aria-hidden />{dict.nav.login}
        </button>
        <button type="button" disabled={busy} onClick={() => { setRecovery(!recovery); setCode(""); setError(""); }}
          className="min-h-11 cursor-pointer text-sm font-semibold text-primary-ink hover:underline">
          {recovery ? t("Dùng ứng dụng xác thực", "Use the authenticator app") : t("Dùng mã khôi phục", "Use a recovery code")}
        </button>
      </div>
    </div>
  );
}
