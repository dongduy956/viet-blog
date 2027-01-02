import { useState, type FormEvent } from "react";
import Link from "next/link";
import { PasswordField } from "@/components/public/PasswordField";
import { useLanguage } from "@/contexts/LanguageContext";
import { accountErrorText } from "@/libs/accountMessages";
import { changePassword } from "@/services/accountSecurityService";
import { AccountSection, primaryButton } from "./AccountSecurity";

type Field = "current" | "next" | "repeat";

const FIELD_ID: Record<Field, string> = { current: "current-password", next: "new-password", repeat: "repeat-password" };

export function PasswordSection({ email }: { email: string }) {
  const { locale, dict } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const [values, setValues] = useState({ current: "", next: "", repeat: "" });
  const [problem, setProblem] = useState<{ field: Field; text: string } | null>(null);
  const [busy, setBusy] = useState(false);
  const [saved, setSaved] = useState(false);

  function reject(field: Field, text: string) {
    setProblem({ field, text });
    document.getElementById(FIELD_ID[field])?.focus();
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (busy) return;
    setSaved(false);
    if (!values.current) return reject("current", t("Hãy nhập mật khẩu hiện tại.", "Enter your current password."));
    if (values.next.length < 8) return reject("next", t("Mật khẩu mới cần ít nhất 8 ký tự.", "The new password needs at least 8 characters."));
    if (values.next !== values.repeat) return reject("repeat", t("Mật khẩu nhập lại chưa khớp.", "The passwords do not match."));
    setProblem(null);
    setBusy(true);
    try {
      await changePassword(values.current, values.next);
      setValues({ current: "", next: "", repeat: "" });
      setSaved(true);
    } catch (failure) {
      reject("current", accountErrorText(failure, locale, t("Chưa đổi được mật khẩu. Vui lòng thử lại.", "The password was not changed. Please try again.")));
    } finally {
      setBusy(false);
    }
  }

  const bind = (field: Field) => ({
    id: FIELD_ID[field], value: values[field], error: problem?.field === field ? problem.text : undefined,
    onChange: (value: string) => { setValues(current => ({ ...current, [field]: value })); setProblem(null); setSaved(false); },
  });

  return (
    <AccountSection id="password-title" title={t("Đổi mật khẩu", "Change password")} description={<>
      {t("Các thiết bị khác sẽ bị đăng xuất. ", "Your other devices are signed out. ")}
      {t("Bạn đăng nhập bằng Google và chưa có mật khẩu? ", "Do you sign in with Google and have no password? ")}
      <Link href="/forgot-password" className="font-semibold text-primary-ink! underline-offset-2 hover:underline">{t("Đặt mật khẩu qua email", "Set one by e-mail")}</Link>.
    </>}>
      <form noValidate onSubmit={submit} className="max-w-md space-y-4">
        {/* Password managers need to know whose password changes. */}
        <input type="text" name="username" autoComplete="username" value={email} readOnly hidden />
        <PasswordField label={t("Mật khẩu hiện tại", "Current password")} autoComplete="current-password" {...bind("current")} />
        <PasswordField label={t("Mật khẩu mới", "New password")} autoComplete="new-password" help={t("Ít nhất 8 ký tự.", "At least 8 characters.")} {...bind("next")} />
        <PasswordField label={t("Nhập lại mật khẩu mới", "Repeat the new password")} autoComplete="new-password" {...bind("repeat")} />
        <button type="submit" disabled={busy} className={primaryButton}>{busy ? dict.auth.processing : t("Đổi mật khẩu", "Change password")}</button>
        {saved && <p role="status" className="text-sm font-medium text-primary-ink">{t("Đã đổi mật khẩu.", "Your password was changed.")}</p>}
      </form>
    </AccountSection>
  );
}
