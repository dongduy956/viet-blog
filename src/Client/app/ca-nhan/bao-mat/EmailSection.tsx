import { useState } from "react";
import { CheckCircleOutlined, MailOutlined, WarningOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { accountErrorText } from "@/libs/accountMessages";
import type { CurrentUserProfile } from "@/libs/api";
import { resendEmailConfirmation } from "@/services/accountSecurityService";
import { AccountSection, quietButton } from "./AccountSecurity";

export function EmailSection({ user, refresh }: { user: CurrentUserProfile; refresh: () => Promise<unknown> }) {
  const { locale, dict } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const [busy, setBusy] = useState(false);
  const [sent, setSent] = useState(false);
  const [error, setError] = useState("");

  async function send() {
    setBusy(true);
    setError("");
    try {
      await resendEmailConfirmation();
      setSent(true);
    } catch (failure) {
      setError(accountErrorText(failure, locale, t("Chưa gửi được email. Vui lòng thử lại.", "The mail was not sent. Please try again.")));
      // Perhaps the link was opened in another tab.
      void refresh().catch(() => undefined);
    } finally {
      setBusy(false);
    }
  }

  return (
    <AccountSection id="email-title" title="Email" description={user.email}>
      {user.isEmailConfirmed ? (
        <p className="flex items-center gap-2 text-sm font-semibold text-primary-ink"><CheckCircleOutlined aria-hidden />{t("Đã xác nhận", "Confirmed")}</p>
      ) : (
        <div className="space-y-3">
          <p className="flex items-start gap-2 text-sm leading-relaxed"><WarningOutlined aria-hidden className="mt-1" />
            {t("Email này chưa được xác nhận. Hãy mở email xác nhận và bấm liên kết trong đó.", "This address is not confirmed yet. Open the confirmation mail and follow its link.")}</p>
          <button type="button" disabled={busy} onClick={() => void send()} className={quietButton}>
            <MailOutlined aria-hidden />{busy ? dict.auth.processing : t("Gửi lại email xác nhận", "Send the confirmation again")}
          </button>
          {sent && !error && <p role="status" className="text-sm text-primary-ink">{t("Đã gửi. Hãy kiểm tra cả mục thư rác.", "Sent. Check your spam folder as well.")}</p>}
          {error && <p role="alert" className="text-sm font-medium text-red-700 dark:text-red-300">{error}</p>}
        </div>
      )}
    </AccountSection>
  );
}
