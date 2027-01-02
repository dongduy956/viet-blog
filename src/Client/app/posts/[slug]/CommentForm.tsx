import { useEffect, useId, useRef, useState, type FormEvent } from "react";
import { SendOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";

/** Writes a comment or a reply, or changes one. The text stays in the field when it could not be sent. */
export function CommentForm({ label, placeholder, submitLabel, initial = "", autoFocus, onSubmit, onCancel }: {
  label: string;
  placeholder?: string;
  submitLabel: string;
  initial?: string;
  autoFocus?: boolean;
  onSubmit: (text: string) => Promise<unknown>;
  onCancel?: () => void;
}) {
  const { dict } = useLanguage();
  const id = useId();
  const field = useRef<HTMLTextAreaElement>(null);
  const [text, setText] = useState(initial);
  const [sending, setSending] = useState(false);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    const element = field.current;
    if (!autoFocus || !element) return;
    element.focus();
    element.setSelectionRange(element.value.length, element.value.length);
  }, [autoFocus]);

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (sending || !text.trim()) {
      field.current?.focus();
      return;
    }
    setSending(true);
    setFailed(false);
    try {
      await onSubmit(text.trim());
      setText("");
    } catch {
      setFailed(true);
      field.current?.focus();
    } finally {
      setSending(false);
    }
  }

  return (
    <form onSubmit={submit} className="space-y-3">
      <label htmlFor={id} className="block text-sm font-semibold wrap-anywhere">{label}</label>
      <textarea id={id} ref={field} readOnly={sending} rows={onCancel ? 3 : 4} maxLength={5000}
        value={text} onChange={event => setText(event.target.value)} placeholder={placeholder}
        aria-invalid={failed || undefined} aria-describedby={`${id}-count${failed ? ` ${id}-error` : ""}`}
        className="block w-full resize-y rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-4 text-base leading-relaxed placeholder:text-text-secondary outline-none focus:border-primary-ink focus:ring-4 focus:ring-(--primary-light)" />
      {failed && <p id={`${id}-error`} role="alert" className="text-sm font-medium text-red-700 dark:text-red-300">{dict.postDetail.commentError}</p>}
      <div className="flex flex-wrap items-center justify-between gap-2">
        <span id={`${id}-count`} className="text-xs text-text-secondary tabular-nums">{text.length} / 5000</span>
        <div className="flex flex-wrap gap-2">
          {onCancel && (
            <button type="button" onClick={onCancel} disabled={sending}
              className="min-h-11 cursor-pointer rounded-full px-5 text-sm font-semibold text-text-secondary hover:bg-(--surface-muted) hover:text-foreground">
              {dict.common.cancel}
            </button>
          )}
          <button type="submit" disabled={sending}
            className="inline-flex min-h-11 cursor-pointer items-center gap-2 rounded-full bg-primary px-5 text-sm font-semibold text-white hover:bg-(--primary-hover) disabled:cursor-progress disabled:opacity-60">
            {sending ? dict.postDetail.submittingComment : submitLabel}<SendOutlined aria-hidden />
          </button>
        </div>
      </div>
    </form>
  );
}
