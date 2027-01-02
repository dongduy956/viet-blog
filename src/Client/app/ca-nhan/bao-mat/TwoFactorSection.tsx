import { useEffect, useState, type FormEvent, type ReactNode } from "react";
import { QRCode } from "antd";
import { CheckCircleOutlined, CopyOutlined, DownloadOutlined } from "@ant-design/icons";
import { PasswordField, accountInput } from "@/components/public/PasswordField";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { useLanguage } from "@/contexts/LanguageContext";
import { accountErrorText } from "@/libs/accountMessages";
import type { TwoFactorSetup } from "@/libs/api";
import { beginTwoFactor, disableTwoFactor, enableTwoFactor, useTwoFactor } from "@/services/accountSecurityService";
import { cleanCode } from "@/services/authService";
import { AccountSection, dangerButton, primaryButton, quietButton } from "./AccountSecurity";

type Step = "overview" | "start" | "scan" | "codes" | "stop";

const PASSWORD = "two-factor-password";
const CODE = "two-factor-setup-code";
const focusField = () => (document.getElementById(PASSWORD) ?? document.getElementById(CODE))?.focus();

export function TwoFactorSection() {
  const { locale, dict } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const query = useTwoFactor();
  const [step, setStep] = useState<Step>("overview");
  const [password, setPassword] = useState("");
  const [code, setCode] = useState("");
  const [setup, setSetup] = useState<TwoFactorSetup>();
  const [codes, setCodes] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [copied, setCopied] = useState(false);
  const enabled = !!query.data?.enabled;

  useEffect(() => { if (step !== "overview") focusField(); }, [step]);

  function go(next: Step) {
    setStep(next);
    setPassword("");
    setCode("");
    setError("");
    setCopied(false);
  }

  async function run(event: FormEvent, problem: string, work: () => Promise<void>) {
    event.preventDefault();
    if (busy) return;
    if (problem) {
      setError(problem);
      focusField();
      return;
    }
    setBusy(true);
    setError("");
    try {
      await work();
    } catch (failure) {
      setError(accountErrorText(failure, locale, t("Chưa thực hiện được. Vui lòng thử lại.", "That did not work. Please try again.")));
      focusField();
    } finally {
      setBusy(false);
    }
  }

  const needsPassword = password ? "" : t("Hãy nhập mật khẩu của bạn.", "Enter your password.");
  const text = codes.join("\n");

  function download() {
    const url = URL.createObjectURL(new Blob([text + "\n"], { type: "text/plain" }));
    const link = Object.assign(document.createElement("a"), { href: url, download: "recovery-codes.txt" });
    link.click();
    URL.revokeObjectURL(url);
  }

  async function copy() {
    try {
      await navigator.clipboard.writeText(text);
      setCopied(true);
    } catch {
      setError(t("Trình duyệt không cho sao chép. Hãy tải tệp hoặc chép tay.", "The browser did not allow copying. Download the file or write the codes down."));
    }
  }

  const cancel = <button type="button" disabled={busy} onClick={() => go("overview")} className={quietButton}>{dict.common.cancel}</button>;
  const passwordStep = (submit: string, className: string, work: () => Promise<void>, note: ReactNode) => (
    <form noValidate onSubmit={event => void run(event, needsPassword, work)} className="max-w-md space-y-4">
      <p className="text-sm leading-relaxed">{note}</p>
      <PasswordField id={PASSWORD} label={t("Mật khẩu của bạn", "Your password")} autoComplete="current-password"
        value={password} error={error} onChange={value => { setPassword(value); setError(""); }} />
      <div className="flex flex-wrap gap-2"><button type="submit" disabled={busy} className={className}>{busy ? dict.auth.processing : submit}</button>{cancel}</div>
    </form>
  );

  return (
    <AccountSection id="two-factor-title" title={t("Xác thực hai bước", "Two-step sign-in")}
      description={t("Mỗi lần đăng nhập cần thêm mã từ ứng dụng trên điện thoại, nên người khác biết mật khẩu cũng không vào được.", "Each sign-in also needs a code from an app on your phone, so a stolen password is not enough.")}>
      {!query.data && <PublicRequestState loading={query.isLoading} error={query.error} onRetry={() => void query.mutate().catch(() => undefined)} />}

      {query.data && step === "overview" && (enabled ? (
        <div className="space-y-4">
          <p className="flex items-center gap-2 text-sm font-semibold text-primary-ink"><CheckCircleOutlined aria-hidden />{t("Đang bật", "On")}</p>
          <p className="text-sm text-text-secondary">
            {t(`Còn ${query.data.recoveryCodesLeft ?? 0} mã khôi phục chưa dùng.`, `${query.data.recoveryCodesLeft ?? 0} unused recovery codes left.`)}{" "}
            {t("Để có mã mới, hãy tắt rồi bật lại.", "To get new codes, turn it off and on again.")}
          </p>
          <button type="button" onClick={() => go("stop")} className={quietButton}>{t("Tắt xác thực hai bước", "Turn off two-step sign-in")}</button>
        </div>
      ) : <button type="button" onClick={() => go("start")} className={primaryButton}>{t("Bật xác thực hai bước", "Turn on two-step sign-in")}</button>)}

      {step === "start" && passwordStep(t("Tiếp tục", "Continue"), primaryButton, async () => {
        setSetup(await beginTwoFactor(password));
        go("scan");
      }, t("Bạn cần một ứng dụng xác thực như Google Authenticator, Microsoft Authenticator hoặc 1Password.", "You need an authenticator app such as Google Authenticator, Microsoft Authenticator or 1Password."))}

      {step === "scan" && setup && (
        <form noValidate className="space-y-5" onSubmit={event => void run(event,
          /^\d{6}$/.test(cleanCode(code)) ? "" : t("Mã gồm đúng 6 chữ số.", "The code has exactly 6 digits."), async () => {
            setCodes(await enableTwoFactor(code));
            go("codes");
            await query.mutate().catch(() => undefined);
          })}>
          <ol className="list-decimal space-y-5 pl-5 text-[15px] leading-relaxed marker:font-semibold">
            <li>
              {t("Quét mã này bằng ứng dụng xác thực.", "Scan this code with the authenticator app.")}
              {/* Scanners need dark squares on white, in the dark theme too. */}
              <div className="mt-3 w-fit rounded-2xl bg-white p-2"><QRCode type="svg" value={setup.uri} size={184} color="#000000" bgColor="#ffffff" bordered={false} /></div>
              <p className="mt-3 text-sm text-text-secondary">{t("Không quét được? Hãy nhập khóa này vào ứng dụng:", "Cannot scan it? Enter this key in the app:")}</p>
              <code className="mt-1 block w-fit rounded-lg bg-(--surface-muted) px-3 py-2 text-sm wrap-anywhere select-all">{setup.secret.replace(/(.{4})(?=.)/g, "$1 ")}</code>
            </li>
            <li>
              <label htmlFor={CODE}>{t("Nhập mã 6 số mà ứng dụng hiển thị.", "Enter the 6-digit code that the app shows.")}</label>
              <input id={CODE} value={code} inputMode="numeric" autoComplete="one-time-code" readOnly={busy}
                onChange={event => { setCode(event.target.value); setError(""); }} aria-invalid={!!error || undefined}
                aria-describedby={error ? "two-factor-setup-error" : undefined} className={`${accountInput} max-w-56 text-lg tracking-widest tabular-nums`} />
              {error && <p id="two-factor-setup-error" role="alert" className="mt-2 text-sm font-medium text-red-700 dark:text-red-300">{error}</p>}
            </li>
          </ol>
          <div className="flex flex-wrap gap-2"><button type="submit" disabled={busy} className={primaryButton}>{busy ? dict.auth.processing : t("Bật xác thực", "Turn on")}</button>{cancel}</div>
        </form>
      )}

      {step === "codes" && (
        <div className="space-y-4">
          <p role="status" className="flex items-center gap-2 font-semibold text-primary-ink"><CheckCircleOutlined aria-hidden />{t("Đã bật xác thực hai bước", "Two-step sign-in is on")}</p>
          <p className="text-[15px] leading-relaxed">{t("Hãy lưu các mã khôi phục này ở nơi an toàn. Khi mất điện thoại, mỗi mã giúp bạn đăng nhập một lần. Chúng chỉ hiển thị lúc này.", "Keep these recovery codes in a safe place. If you lose your phone, each one signs you in once. They are shown only now.")}</p>
          <ul aria-label={t("Mã khôi phục", "Recovery codes")} className="grid w-fit grid-cols-2 gap-x-8 gap-y-2 rounded-2xl bg-(--surface-muted) p-5 font-mono text-sm">
            {codes.map(item => <li key={item}>{item}</li>)}
          </ul>
          <div className="flex flex-wrap gap-2">
            <button type="button" onClick={download} className={quietButton}><DownloadOutlined aria-hidden />{t("Tải tệp", "Download")}</button>
            <button type="button" onClick={() => void copy()} className={quietButton}><CopyOutlined aria-hidden />{copied ? dict.common.copied : t("Sao chép", "Copy")}</button>
            <button type="button" onClick={() => { setCodes([]); setSetup(undefined); go("overview"); }} className={primaryButton}>{t("Tôi đã lưu mã", "I saved the codes")}</button>
          </div>
          {error && <p role="alert" className="text-sm font-medium text-red-700 dark:text-red-300">{error}</p>}
        </div>
      )}

      {step === "stop" && passwordStep(t("Tắt xác thực hai bước", "Turn off two-step sign-in"), dangerButton, async () => {
        await disableTwoFactor(password);
        go("overview");
        await query.mutate().catch(() => undefined);
      }, t("Sau khi tắt, chỉ cần mật khẩu là đăng nhập được. Các mã khôi phục cũ cũng hết hiệu lực.", "After this, the password alone is enough to sign in. The old recovery codes stop working."))}
    </AccountSection>
  );
}
