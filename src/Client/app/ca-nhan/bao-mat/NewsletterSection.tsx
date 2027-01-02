import { useState } from "react";
import { useLanguage } from "@/contexts/LanguageContext";
import { accountErrorText } from "@/libs/accountMessages";
import type { CurrentUserProfile } from "@/libs/api";
import { unsubscribeMyNewsletter } from "@/services/notificationService";
import { AccountSection, quietButton } from "./AccountSecurity";

export function NewsletterSection({ user }: { user: CurrentUserProfile }) {
  const { locale, dict } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const [state, setState] = useState<"idle" | "busy" | "done">("idle");
  const [error, setError] = useState("");

  async function stop() {
    setState("busy");
    setError("");
    try {
      await unsubscribeMyNewsletter();
      setState("done");
    } catch (failure) {
      setError(accountErrorText(failure, locale, t("Chưa ngừng được bản tin. Vui lòng thử lại.", "The newsletter was not stopped. Please try again.")));
      setState("idle");
    }
  }

  return (
    <AccountSection id="newsletter-title" title={t("Bản tin qua email", "Newsletter")} description={user.isEmailConfirmed
      ? t(`Ngừng gửi bản tin tới ${user.email}. Bạn có thể đăng ký lại ở cuối các trang bài viết.`, `Stop sending the newsletter to ${user.email}. You can subscribe again next to the posts.`)
      : t("Hãy xác nhận email trước, hoặc dùng liên kết ngừng nhận ở cuối mỗi bản tin.", "Confirm your address first, or use the link at the end of each newsletter.")}>
      {user.isEmailConfirmed && <>
        {state === "done" ? <p role="status" className="text-sm font-medium text-primary-ink">{t("Bạn sẽ không nhận bản tin nữa.", "You will not receive the newsletter any more.")}</p>
          : <button type="button" disabled={state === "busy"} onClick={() => void stop()} className={quietButton}>{state === "busy" ? dict.auth.processing : t("Ngừng nhận bản tin", "Unsubscribe")}</button>}
        {error && <p role="alert" className="mt-3 text-sm font-medium text-red-700 dark:text-red-300">{error}</p>}
      </>}
    </AccountSection>
  );
}
