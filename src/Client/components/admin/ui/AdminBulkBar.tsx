"use client";

import React from "react";
import { Button } from "antd";
import { CloseOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";

export interface AdminBulkBarProps {
  count: number;
  itemLabel: string;
  onClear: () => void;
  actions: React.ReactNode;
}

export function AdminBulkBar({
  count,
  itemLabel,
  onClear,
  actions,
}: AdminBulkBarProps) {
  const { locale } = useLanguage();
  if (count <= 0) return null;

  const isVi = locale === "vi";

  return (
    <div
      role="region"
      aria-live="polite"
      className="flex flex-wrap items-center justify-between gap-2.5 rounded-xl border border-[#235c52]/25 dark:border-[#34d399]/25 bg-[var(--primary-light)] px-3.5 py-2"
    >
      <div className="flex flex-wrap items-center gap-2 text-xs text-[var(--foreground)]">
        <span className="inline-flex items-center justify-center rounded-md bg-[#235c52] dark:bg-[#2a6f63] px-2 py-0.5 text-xs font-semibold text-white tabular-nums">
          {count}
        </span>
        <span className="font-medium">
          {isVi ? `Đã chọn ${count} ${itemLabel}` : `${count} ${itemLabel} selected`}
        </span>
        <Button
          type="text"
          size="small"
          icon={<CloseOutlined className="text-[10px]" />}
          onClick={onClear}
          className="!min-h-[36px] sm:!h-9 px-2.5 text-xs font-medium !text-[var(--text-secondary)] hover:!text-[var(--foreground)]"
        >
          {isVi ? "Bỏ chọn" : "Clear"}
        </Button>
      </div>

      <div className="flex flex-wrap items-center gap-2">{actions}</div>
    </div>
  );
}
