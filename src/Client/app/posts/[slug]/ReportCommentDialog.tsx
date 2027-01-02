import { useId, useState } from "react";
import { App, Input, Modal, Radio } from "antd";
import { useLanguage } from "@/contexts/LanguageContext";
import { reportComment } from "@/services/postService";

const REASONS = [
  ["Spam hoặc quảng cáo", "Spam or advertising"],
  ["Xúc phạm, quấy rối", "Insults or harassment"],
  ["Nội dung sai sự thật", "False information"],
  ["Nội dung không phù hợp", "Inappropriate content"],
] as const;
const OTHER = "other";

export function ReportCommentDialog({ commentId, author, onClose }: { commentId: number; author: string; onClose: () => void }) {
  const { locale } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const { message } = App.useApp();
  const id = useId();
  const [reason, setReason] = useState("");
  const [details, setDetails] = useState("");
  const [error, setError] = useState("");
  const [sending, setSending] = useState(false);

  async function send() {
    const text = reason === OTHER ? details.trim() : [reason, details.trim()].filter(Boolean).join(": ");
    if (!text) {
      setError(reason ? t("Hãy mô tả ngắn gọn vấn đề.", "Describe the problem in a few words.") : t("Hãy chọn một lý do.", "Choose a reason."));
      return;
    }
    setSending(true);
    setError("");
    try {
      await reportComment(commentId, text);
      message.success(t("Đã gửi báo cáo. Ban quản trị sẽ xem xét.", "Report sent. A moderator will look at it."));
      onClose();
    } catch {
      setError(t("Chưa gửi được báo cáo. Vui lòng thử lại.", "The report was not sent. Please try again."));
      setSending(false);
    }
  }

  return (
    <Modal open title={t(`Báo cáo bình luận của ${author}`, `Report the comment by ${author}`)} onCancel={onClose} onOk={() => void send()}
      okText={t("Gửi báo cáo", "Send report")} cancelText={t("Hủy", "Cancel")} confirmLoading={sending}>
      <div className="space-y-4 py-2">
        <Radio.Group aria-label={t("Lý do", "Reason")} value={reason}
          onChange={event => { setReason(event.target.value); setError(""); }} className="flex! flex-col">
          {REASONS.map(([vi, en]) => <Radio key={vi} value={t(vi, en)} className="min-h-11 items-center!">{t(vi, en)}</Radio>)}
          <Radio value={OTHER} className="min-h-11 items-center!">{t("Lý do khác", "Another reason")}</Radio>
        </Radio.Group>
        <div>
          <label htmlFor={id} className="mb-1.5 block text-sm font-semibold">
            {reason === OTHER ? t("Mô tả vấn đề", "Describe the problem") : t("Mô tả thêm (không bắt buộc)", "More details (optional)")}
          </label>
          <Input.TextArea id={id} value={details} maxLength={400} showCount rows={3} status={error && reason === OTHER ? "error" : undefined}
            aria-describedby={error ? `${id}-error` : undefined} onChange={event => { setDetails(event.target.value); setError(""); }} />
        </div>
        {error && <p id={`${id}-error`} role="alert" className="text-sm font-medium text-red-700 dark:text-red-300">{error}</p>}
      </div>
    </Modal>
  );
}
