"use client";

import dayjs from "dayjs";
import { DatePicker } from "antd";
import { useLanguage } from "@/contexts/LanguageContext";

/** Form field for a moment. The value is an ISO time in UTC, the person sees local time. */
export function ScheduleField({ id, value, onChange, disabled }: {
  id?: string;
  value?: string | null;
  onChange?: (value: string | undefined) => void;
  disabled?: boolean;
}) {
  const { locale } = useLanguage();
  const zone = Intl.DateTimeFormat().resolvedOptions().timeZone;
  return (
    <>
      <DatePicker
        id={id}
        className="w-full"
        format="DD/MM/YYYY HH:mm"
        showTime={{ format: "HH:mm", minuteStep: 5 }}
        showNow={false}
        disabled={disabled}
        value={value ? dayjs(value) : null}
        minDate={dayjs()}
        onChange={next => onChange?.(next ? next.second(0).millisecond(0).toISOString() : undefined)}
        placeholder={locale === "en" ? "Publish immediately" : "Đăng ngay"}
      />
      <p className="m-0 mt-1.5 text-[13px] leading-relaxed text-text-secondary">
        {locale === "en" ? `Leave empty to publish immediately. Time zone: ${zone}.` : `Để trống nếu muốn đăng ngay. Múi giờ: ${zone}.`}
      </p>
    </>
  );
}
