"use client";

import React from "react";
import { LeftOutlined, RightOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";

export interface CursorPaginationProps {
  hasPrev: boolean;
  hasNext: boolean;
  onPrev: () => void;
  onNext: () => void;
  count?: number;
  currentPage?: number;
  itemName?: string;
  isLoading?: boolean;
}

export const CursorPagination: React.FC<CursorPaginationProps> = ({
  hasPrev,
  hasNext,
  onPrev,
  onNext,
  count = 0,
  currentPage,
  itemName,
  isLoading = false,
}) => {
  const { locale } = useLanguage();
  const english = locale === "en";
  const resolvedItemName = itemName ?? (english ? "records" : "bản ghi");

  return (
    <div className="flex flex-col sm:flex-row items-center justify-between gap-2.5 px-3.5 py-2.5 border-t border-[var(--border-subtle)] bg-[var(--surface-muted)]">
      {/* Left side: Information count */}
      <div className="flex items-center gap-1.5 text-xs text-[var(--text-secondary)] tabular-nums">
        <span>{english ? "Showing" : "Hiển thị"}</span>
        <span className="font-semibold text-[var(--foreground)] tabular-nums">{count}</span>
        <span>{resolvedItemName}</span>
        {typeof currentPage === "number" && currentPage > 1 && (
          <span className="ml-1 inline-flex items-center px-1.5 py-0.5 rounded-md text-[11px] font-semibold tabular-nums bg-[var(--primary-light)] text-[#235c52] dark:text-[#34d399] border border-[#235c52]/20 dark:border-[#34d399]/25">
            {english ? "Page" : "Trang"} {currentPage}
          </span>
        )}
      </div>

      {/* Right side: Cursor-based Before / After Navigation */}
      <div className="flex items-center gap-1.5">
        <button
          type="button"
          disabled={!hasPrev || isLoading}
          onClick={onPrev}
          aria-label={english ? "Previous page" : "Trang trước"}
          className={`inline-flex items-center gap-1.5 min-h-[44px] sm:min-h-[36px] sm:h-9 px-3 rounded-lg text-xs font-medium transition-colors duration-150 border select-none focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399] ${
            !hasPrev || isLoading
              ? "bg-[var(--surface-muted)] text-[var(--text-secondary)]/50 border-[var(--border-subtle)] cursor-not-allowed"
              : "bg-[var(--surface-card)] hover:bg-[var(--primary-light)] text-[var(--foreground)] hover:text-[#235c52] dark:hover:text-[#34d399] border-[var(--border-subtle)] hover:border-[#235c52]/40 dark:hover:border-[#34d399]/40 cursor-pointer"
          }`}
        >
          <LeftOutlined className="text-[10px]" />
          <span>{english ? "Previous" : "Trước"}</span>
        </button>

        <button
          type="button"
          disabled={!hasNext || isLoading}
          onClick={onNext}
          aria-label={english ? "Next page" : "Trang tiếp theo"}
          className={`inline-flex items-center gap-1.5 min-h-[44px] sm:min-h-[36px] sm:h-9 px-3 rounded-lg text-xs font-medium transition-colors duration-150 border select-none focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399] ${
            !hasNext || isLoading
              ? "bg-[var(--surface-muted)] text-[var(--text-secondary)]/50 border-[var(--border-subtle)] cursor-not-allowed"
              : "bg-[var(--surface-card)] hover:bg-[var(--primary-light)] text-[var(--foreground)] hover:text-[#235c52] dark:hover:text-[#34d399] border-[var(--border-subtle)] hover:border-[#235c52]/40 dark:hover:border-[#34d399]/40 cursor-pointer"
          }`}
        >
          <span>{english ? "Next" : "Sau"}</span>
          <RightOutlined className="text-[10px]" />
        </button>
      </div>
    </div>
  );
};

