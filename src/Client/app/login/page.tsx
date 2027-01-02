"use client";

import { Suspense, useState, type FormEvent } from "react";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import {
  ArrowRightOutlined, CheckCircleOutlined, EyeInvisibleOutlined, EyeOutlined,
  LoadingOutlined, LockOutlined, MailOutlined, UserOutlined,
} from "@ant-design/icons";
import { App } from "antd";
import { PublicHeader } from "@/components/public/PublicHeader";
import { PublicFooter } from "@/components/public/PublicFooter";
import { GoogleSignIn } from "@/components/auth/GoogleSignIn";
import { TwoFactorForm } from "@/components/auth/TwoFactorForm";
import { getLocalReturnUrl, useLogin, useRegister, type LoginResult } from "@/services/authService";
import { accountErrorText } from "@/libs/accountMessages";
import { useLanguage } from "@/contexts/LanguageContext";
import { useSiteSettings } from "@/services/settingsService";

const field = "relative flex min-h-12 items-center gap-3 rounded-xl border border-(--border-subtle) bg-background px-4 text-base text-text-secondary transition-colors hover:border-primary/40 focus-within:border-primary-ink focus-within:ring-4 focus-within:ring-(--primary-light) has-aria-invalid:border-red-500";
const input = "min-w-0 flex-1 bg-transparent py-3 text-base text-foreground outline-none placeholder:text-sm placeholder:text-text-secondary";
const label = "mb-2 block text-sm font-semibold";

function AccountForm() {
  const router = useRouter();
  const params = useSearchParams();
  const { dict, locale } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const a = dict.auth;
  const { registrationEnabled } = useSiteSettings();
  const wantsAccount = params.get("tab") === "register";
  const registering = wantsAccount && registrationEnabled;
  const returnUrl = getLocalReturnUrl(params.get("returnUrl"), "/");
  const login = useLogin();
  const register = useRegister();
  const busy = login.isMutating || register.isMutating;
  const { message } = App.useApp();
  const [email, setEmail] = useState("");
  const [name, setName] = useState("");
  const [password, setPassword] = useState("");
  const [visible, setVisible] = useState(false);
  const [remember, setRemember] = useState(true);
  const [error, setError] = useState("");
  const [registered, setRegistered] = useState(false);
  const [invalid, setInvalid] = useState("");
  const [ticket, setTicket] = useState("");

  function switchMode(next: boolean, success = false) {
    const url = new URL(window.location.href);
    if (next) url.searchParams.set("tab", "register");
    else url.searchParams.delete("tab");
    window.history.replaceState(null, "", url);
    setVisible(false);
    setPassword("");
    setInvalid("");
    setError("");
    setRegistered(success);
  }

  function signedIn() {
    message.success(a.loginSuccess);
    router.push(returnUrl);
  }

  function continueLogin(result: LoginResult) {
    if (result.twoFactorTicket) setTicket(result.twoFactorTicket);
    else signedIn();
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy) return;
    setError("");
    setRegistered(false);
    const form = event.currentTarget;
    function reject(field: string, reason: string) {
      setInvalid(field);
      setError(reason);
      form.querySelector<HTMLInputElement>("#" + field)?.focus();
    }
    if (registering && !name.trim()) return reject("full-name", a.fullNamePlaceholder);
    if (!email.trim()) return reject("identity", registering ? a.emailPlaceholder : t("Nhập email hoặc tên đăng nhập", "Enter your email or username"));
    if (registering && !form.querySelector<HTMLInputElement>("#identity")?.validity.valid) {
      return reject("identity", t("Vui lòng nhập email hợp lệ.", "Enter a valid email address."));
    }
    if (!password.trim()) return reject("password", a.passwordPlaceholder);
    if (registering && password.length < 8) return reject("password", t("Mật khẩu cần ít nhất 8 ký tự.", "Use at least 8 characters."));
    setInvalid("");
    try {
      if (registering) {
        await register.register({ username: name.trim(), displayName: name.trim(), email: email.trim(), password });
        switchMode(false, true);
      } else {
        continueLogin(await login.login({ username: email.trim(), password }, remember));
      }
    } catch (failure) {
      setError(accountErrorText(failure, locale, registering ? t("Không thể tạo tài khoản. Vui lòng thử lại.", "Could not create account. Please try again.") : a.loginFailed));
    }
  }

  if (ticket)
    return (
      <div className="min-w-0 self-center p-5 sm:p-9 lg:p-10 xl:px-12">
        <TwoFactorForm ticket={ticket} remember={remember} onDone={signedIn} onBack={() => { setTicket(""); setPassword(""); }} />
      </div>
    );

  const passwordAction = visible ? t("Ẩn mật khẩu", "Hide password") : t("Hiện mật khẩu", "Show password");
  return (
    <div className="min-w-0 p-5 sm:p-9 lg:p-10 xl:px-12">
      {registrationEnabled && <div className="mb-7 grid grid-cols-2 gap-1 rounded-2xl bg-(--surface-muted) p-1.5">
        {[false, true].map(next => (
          <button type="button" key={String(next)} aria-pressed={registering === next} disabled={busy}
            onClick={() => { if (registering !== next) switchMode(next); }}
            className="min-h-11 cursor-pointer rounded-xl text-sm font-semibold text-text-secondary transition-colors hover:text-primary-ink aria-pressed:bg-(--surface-card) aria-pressed:text-primary-ink aria-pressed:shadow-sm">
            {next ? a.tabRegister : a.tabLogin}
          </button>
        ))}
      </div>}
      {wantsAccount && !registrationEnabled && (
        <p role="status" className="mb-6 rounded-xl bg-(--primary-light) p-3.5 text-sm leading-relaxed text-primary-ink">{a.registrationClosed}</p>
      )}
      <h1 className="text-[26px] leading-tight font-bold tracking-tight sm:text-3xl">
        {registering ? a.createAccountBtn : t("Chào mừng trở lại", "Welcome back")}
      </h1>
      <p className="mt-2 text-[15px] leading-relaxed text-text-secondary">
        {registering ? t("Tạo thư viện riêng và theo dõi tác giả bạn yêu thích.", "Build your library and follow your favorite authors.") : t("Đăng nhập để đọc tiếp những bài bạn đã lưu.", "Sign in to pick up where you left off.")}
      </p>
      {registered && <div role="status" className="mt-4 flex items-center gap-2 rounded-xl bg-(--primary-light) p-3 text-sm text-primary-ink">
        <CheckCircleOutlined aria-hidden />{a.registerSuccess} {t("Hãy mở email chúng tôi vừa gửi để xác nhận địa chỉ của bạn.", "Open the e-mail we just sent to confirm your address.")}
      </div>}
      <form noValidate onSubmit={submit} className="mt-6 space-y-4" onInput={() => { setError(""); setInvalid(""); }}>
        {registering && (
          <div>
            <label htmlFor="full-name" className={label}>{a.fullName}</label>
            <div className={field}>
              <UserOutlined aria-hidden />
              <input id="full-name" name="name" autoComplete="name" required value={name} onChange={e => setName(e.target.value)}
                aria-invalid={invalid === "full-name"} aria-describedby={invalid === "full-name" ? "form-error" : undefined}
                className={input} disabled={busy} placeholder={a.fullNamePlaceholder} />
            </div>
          </div>
        )}
        <div>
          <label htmlFor="identity" className={label}>{registering ? a.email : t("Email hoặc tên đăng nhập", "Email or username")}</label>
          <div className={field}>
            <MailOutlined aria-hidden />
            <input id="identity" name={registering ? "email" : "username"} type={registering ? "email" : "text"} required
              autoComplete={registering ? "email" : "username"} autoCapitalize="none" spellCheck={false}
              value={email} onChange={e => setEmail(e.target.value)} disabled={busy} className={input}
              aria-invalid={invalid === "identity"} aria-describedby={invalid === "identity" ? "form-error" : undefined}
              placeholder={registering ? a.emailPlaceholder : t("Email hoặc tên đăng nhập", "Email or username")} />
          </div>
        </div>
        <div>
          <label htmlFor="password" className={label}>{a.password}</label>
          <div className={field}>
            <LockOutlined aria-hidden />
            <input id="password" name="password" type={visible ? "text" : "password"} required disabled={busy}
              autoComplete={registering ? "new-password" : "current-password"} value={password} onChange={e => setPassword(e.target.value)}
              aria-invalid={invalid === "password"} aria-describedby={invalid === "password" ? "form-error" : registering ? "password-help" : undefined}
              className={input} placeholder={t("Nhập mật khẩu", "Enter password")} />
            <button type="button" className="-mr-3 grid size-11 cursor-pointer place-items-center rounded-lg text-lg hover:text-primary-ink"
              aria-label={passwordAction} title={passwordAction} onClick={() => setVisible(!visible)}>
              {visible ? <EyeInvisibleOutlined aria-hidden /> : <EyeOutlined aria-hidden />}
            </button>
          </div>
          {registering && <p id="password-help" className="mt-2 text-[13px] text-text-secondary">{t("Dùng ít nhất 8 ký tự.", "Use at least 8 characters.")}</p>}
        </div>
        {!registering && <div className="flex flex-wrap items-center justify-between gap-x-2 text-[13px] sm:text-sm">
          <label className="inline-flex min-h-11 cursor-pointer items-center gap-2 text-text-secondary">
            <input type="checkbox" checked={remember} disabled={busy} onChange={e => setRemember(e.target.checked)} className="size-4 accent-primary" />{a.rememberMe}
          </label>
          <Link href="/forgot-password" className="inline-flex min-h-11 items-center font-semibold text-primary-ink! hover:underline">{a.forgotPassword}</Link>
        </div>}
        {error && <p role="alert" id="form-error" className="text-sm font-medium wrap-anywhere text-red-700 dark:text-red-300">{error}</p>}
        <button type="submit" disabled={busy} className="inline-flex min-h-12 w-full cursor-pointer items-center justify-center gap-2.5 rounded-xl bg-primary px-5 text-[15px] font-semibold text-white transition-colors hover:bg-(--primary-hover) disabled:cursor-wait disabled:opacity-70">
          {busy ? <><LoadingOutlined aria-hidden />{a.processing}</> : <>{registering ? a.createAccountBtn : a.loginBtn}<ArrowRightOutlined aria-hidden /></>}
        </button>
      </form>
      <GoogleSignIn remember={remember} onResult={continueLogin} />
      <p className="mt-5 text-center text-[13px] leading-relaxed text-text-secondary">
        {a.termsAgreementPre} <Link href="/terms" className="font-medium text-primary-ink! underline-offset-2 hover:underline">{a.terms}</Link>{" "}
        {a.and} <Link href="/privacy" className="font-medium text-primary-ink! underline-offset-2 hover:underline">{a.privacy}</Link> {a.termsAgreementPost}
      </p>
    </div>
  );
}

export default function LoginPage() {
  const { locale, dict } = useLanguage();
  return (
    <div className="flex min-h-screen flex-col bg-background text-foreground">
      <PublicHeader />
      <main className="mx-auto flex w-full max-w-6xl flex-1 items-center px-4 py-6 sm:px-6 sm:py-10 lg:py-12">
        <div className="mx-auto grid w-full max-w-xl overflow-hidden rounded-3xl border border-(--border-subtle) bg-(--surface-card) shadow-sm lg:max-w-none lg:grid-cols-[.96fr_1.04fr]">
          <aside className="hidden flex-col justify-center gap-10 bg-(--primary-light) px-10 py-12 lg:flex xl:px-12 dark:bg-[#142b2b]">
            <div>
              <p className="text-4xl leading-tight font-bold tracking-tight text-balance text-[#153f38] xl:text-[40px] dark:text-white">
                {locale === "en" ? "Your reading corner" : "Góc đọc của riêng bạn"}
              </p>
              <p className="mt-4 text-[17px] leading-relaxed text-pretty text-text-secondary dark:text-slate-300">
                {locale === "en" ? "Save stories for later, follow writers you love and keep track of what you’ve read." : "Lưu bài để đọc sau, theo dõi những cây bút yêu thích và xem lại hành trình đọc của bạn."}
              </p>
            </div>
            <div aria-hidden className="aspect-[560/292] bg-[url('/images/reading-corner.svg')] bg-contain bg-center bg-no-repeat dark:brightness-90" />
          </aside>
          <Suspense fallback={<p role="status" className="p-10">{dict.common.loadingData}</p>}><AccountForm /></Suspense>
        </div>
      </main>
      <PublicFooter />
    </div>
  );
}
