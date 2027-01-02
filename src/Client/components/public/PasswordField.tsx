"use client";

import { useState, type Ref } from "react";
import { EyeInvisibleOutlined, EyeOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";

export const accountInput = "mt-2 block min-h-12 w-full rounded-xl border border-(--border-subtle) bg-background px-4 py-3 text-base outline-none transition-colors focus:border-primary-ink focus:ring-4 focus:ring-(--primary-light) aria-invalid:border-red-500";

export function PasswordField({ id, label, help, error, value, onChange, autoComplete, disabled, ref }: {
  id: string;
  label: string;
  help?: string;
  error?: string;
  value: string;
  onChange: (value: string) => void;
  autoComplete: "current-password" | "new-password";
  disabled?: boolean;
  ref?: Ref<HTMLInputElement>;
}) {
  const { locale } = useLanguage();
  const [visible, setVisible] = useState(false);
  const action = locale === "en" ? (visible ? "Hide password" : "Show password") : (visible ? "Ẩn mật khẩu" : "Hiện mật khẩu");
  const described = [help && `${id}-help`, error && `${id}-error`].filter(Boolean).join(" ");
  return (
    <div>
      <label htmlFor={id} className="text-sm font-semibold">{label}</label>
      <div className="relative">
        <input id={id} ref={ref} type={visible ? "text" : "password"} autoComplete={autoComplete} value={value} disabled={disabled}
          onChange={event => onChange(event.target.value)} aria-invalid={!!error || undefined} aria-describedby={described || undefined}
          className={`${accountInput} pr-14`} />
        <button type="button" onClick={() => setVisible(!visible)} aria-label={`${action}: ${label}`} title={action}
          className="absolute top-1/2 right-1 grid size-11 -translate-y-1/2 cursor-pointer place-items-center rounded-lg text-lg text-text-secondary hover:text-primary-ink">
          {visible ? <EyeInvisibleOutlined aria-hidden /> : <EyeOutlined aria-hidden />}
        </button>
      </div>
      {help && <p id={`${id}-help`} className="mt-2 text-[13px] text-text-secondary">{help}</p>}
      {error && <p id={`${id}-error`} role="alert" className="mt-2 text-sm font-medium wrap-anywhere text-red-700 dark:text-red-300">{error}</p>}
    </div>
  );
}
