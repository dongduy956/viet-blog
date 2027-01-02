import { useRef, useState } from "react";
import { App, Modal } from "antd";
import { useRouter } from "next/navigation";
import { PasswordField } from "@/components/public/PasswordField";
import { useLanguage } from "@/contexts/LanguageContext";
import { accountErrorText } from "@/libs/accountMessages";
import { deleteAccount } from "@/services/accountSecurityService";
import { AccountSection, dangerButton } from "./AccountSecurity";

export function DeleteAccountSection({ username }: { username: string }) {
  const { locale } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const { message } = App.useApp();
  const router = useRouter();
  const field = useRef<HTMLInputElement>(null);
  const [open, setOpen] = useState(false);
  const [password, setPassword] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  function close() {
    setOpen(false);
    setPassword("");
    setError("");
  }

  async function remove() {
    if (busy) return;
    if (!password) {
      setError(t("Hãy nhập mật khẩu của bạn.", "Enter your password."));
      field.current?.focus();
      return;
    }
    setBusy(true);
    setError("");
    try {
      await deleteAccount(password);
      message.success(t("Đã xóa tài khoản của bạn.", "Your account was deleted."));
      router.replace("/");
    } catch (failure) {
      setError(accountErrorText(failure, locale, t("Chưa xóa được tài khoản. Vui lòng thử lại.", "The account was not deleted. Please try again.")));
      setBusy(false);
      field.current?.focus();
    }
  }

  return (
    <AccountSection danger id="delete-title" title={t("Xóa tài khoản", "Delete account")}
      description={t("Xóa thông tin cá nhân, bài đã lưu, lịch sử đọc và lượt theo dõi. Không thể hoàn tác.", "Removes your personal details, saved posts, reading history and follows. This cannot be undone.")}>
      <button type="button" onClick={() => setOpen(true)} className={dangerButton}>{t("Xóa tài khoản", "Delete account")}</button>
      <Modal open={open} onCancel={busy ? undefined : close} onOk={() => void remove()} confirmLoading={busy} destroyOnHidden
        afterOpenChange={visible => { if (visible) field.current?.focus(); }}
        title={t(`Xóa tài khoản @${username}?`, `Delete the account @${username}?`)}
        okText={t("Xóa vĩnh viễn", "Delete permanently")} cancelText={t("Giữ tài khoản", "Keep the account")} okButtonProps={{ danger: true }}>
        <form noValidate onSubmit={event => { event.preventDefault(); void remove(); }} className="space-y-4 py-2">
          <ul className="list-disc space-y-1.5 pl-5 leading-relaxed">
            <li>{t("Bạn bị đăng xuất khỏi mọi thiết bị và không đăng nhập lại được.", "You are signed out everywhere and cannot sign in again.")}</li>
            <li>{t("Bài đã đăng và bình luận vẫn còn nhưng không mang tên bạn nữa.", "Published posts and comments stay, without your name.")}</li>
            <li>{t("Bản tin và thông báo sẽ ngừng gửi tới bạn.", "Newsletters and notifications stop.")}</li>
          </ul>
          <PasswordField id="delete-password" ref={field} label={t("Nhập mật khẩu để xác nhận", "Enter your password to confirm")} autoComplete="current-password"
            value={password} error={error} disabled={busy} onChange={value => { setPassword(value); setError(""); }} />
        </form>
      </Modal>
    </AccountSection>
  );
}
