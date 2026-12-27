"use client";

import React from "react";
import { Button, Input, Tooltip } from "antd";
import {
  CloseOutlined,
  FilterOutlined,
  RotateLeftOutlined,
  SearchOutlined,
} from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";

export interface AdminFilterSearchConfig {
  value: string;
  onChange: (value: string) => void;
  placeholder?: string;
  className?: string;
}

export interface AdminFilterChip {
  key: string;
  label: string;
  onRemove?: () => void;
}

export interface AdminFilterBarProps {
  search?: AdminFilterSearchConfig | React.ReactNode;
  filters?: React.ReactNode;
  advanced?: React.ReactNode;
  showAdvanced?: boolean;
  onToggleAdvanced?: () => void;
  advancedLabel?: string;
  activeFilterChips?: AdminFilterChip[];
  onReset?: () => void;
  resetLabel?: string;
  totalText?: React.ReactNode;
}

function isSearchConfig(
  value: AdminFilterSearchConfig | React.ReactNode,
): value is AdminFilterSearchConfig {
  return (
    typeof value === "object" &&
    value !== null &&
    !React.isValidElement(value) &&
    "value" in value &&
    "onChange" in value
  );
}

export function AdminFilterBar({
  search,
  filters,
  advanced,
  showAdvanced = false,
  onToggleAdvanced,
  advancedLabel,
  activeFilterChips,
  onReset,
  resetLabel,
  totalText,
}: AdminFilterBarProps) {
  const { locale, t } = useLanguage();
  const resolvedAdvancedLabel =
    advancedLabel ??
    (t("admin.advancedFilters") !== "admin.advancedFilters"
      ? t("admin.advancedFilters")
      : locale === "vi"
        ? "Bộ lọc nâng cao"
        : "Advanced filters");
  const resolvedResetLabel =
    resetLabel ??
    (t("admin.resetFilters") !== "admin.resetFilters"
      ? t("admin.resetFilters")
      : locale === "vi"
        ? "Đặt lại"
        : "Reset");

  const hasActiveChips = Boolean(activeFilterChips && activeFilterChips.length > 0);
  const showResetButton =
    Boolean(onReset) && (activeFilterChips === undefined || hasActiveChips);

  return (
    <section aria-label={locale === "vi" ? "Tìm kiếm và lọc" : "Search and filter"} className="admin-filters rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-3.5 sm:p-4 space-y-3 shadow-2xs">
      <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-2.5">
        <div className="admin-filter-controls flex flex-wrap items-center gap-2.5 flex-1 min-w-0">
          {search &&
            (isSearchConfig(search) ? (
              <div className={`w-full sm:w-auto sm:min-w-64 sm:max-w-md sm:flex-1 ${search.className ?? ""}`}>
                <Input
                  allowClear
                  prefix={
                    <SearchOutlined className="text-xs text-[var(--text-secondary)]" />
                  }
                  aria-label={search.placeholder || (locale === "vi" ? "Tìm kiếm" : "Search")}
                  placeholder={search.placeholder}
                  value={search.value}
                  onChange={(e) => search.onChange(e.target.value)}
                  className="!w-full !h-9 !rounded-lg !border-[var(--border-subtle)] text-[13px]"
                />
              </div>
            ) : (
              search
            ))}

          {filters}

          {advanced && onToggleAdvanced && (
            <Button
              type="default"
              icon={<FilterOutlined className="text-xs" />}
              onClick={onToggleAdvanced}
              aria-expanded={showAdvanced}
              className={`!h-9 !rounded-lg text-xs font-medium inline-flex items-center ${
                showAdvanced
                  ? "!border-[#235c52] dark:!border-[#34d399] !bg-[var(--primary-light)] !text-[#235c52] dark:!text-[#34d399]"
                  : "!border-[var(--border-subtle)] !bg-[var(--surface-card)] !text-[var(--text-secondary)] hover:!text-[var(--foreground)]"
              }`}
            >
              {resolvedAdvancedLabel}
            </Button>
          )}

          {showResetButton && onReset && (
            <Button
              type="text"
              icon={<RotateLeftOutlined className="text-xs" />}
              onClick={onReset}
              className="!h-9 !rounded-lg px-2.5 text-xs font-medium !text-[var(--text-secondary)] hover:!text-[var(--foreground)] hover:!bg-[var(--surface-muted)] inline-flex items-center"
            >
              {resolvedResetLabel}
            </Button>
          )}
        </div>

        {totalText !== undefined && totalText !== null && (
          <div className="text-[13px] text-text-secondary font-medium tabular-nums shrink-0 self-end lg:self-auto max-lg:sr-only">
            {totalText}
          </div>
        )}
      </div>

      {advanced && showAdvanced && (
        <div className="rounded-lg border border-[var(--border-subtle)] bg-[var(--surface-muted)] p-3">
          {advanced}
        </div>
      )}

      {hasActiveChips && activeFilterChips && (
        <div className="flex flex-wrap items-center gap-1.5 pt-0.5 wrap-anywhere">
          {activeFilterChips.map((chip) => (
            <span
              key={chip.key}
              className={`inline-flex items-center gap-0.5 rounded-md border border-[var(--border-subtle)] bg-[var(--surface-muted)] pl-2.5 text-xs text-[var(--foreground)] ${
                chip.onRemove ? "pr-0" : "pr-2.5 py-1.5"
              }`}
            >
              <span>{chip.label}</span>
              {chip.onRemove && (
                <Tooltip
                  title={
                    locale === "vi"
                      ? `Bỏ lọc: ${chip.label}`
                      : `Remove filter: ${chip.label}`
                  }
                >
                  <button
                    type="button"
                    onClick={chip.onRemove}
                    aria-label={
                      locale === "vi"
                        ? `Bỏ lọc: ${chip.label}`
                        : `Remove filter: ${chip.label}`
                    }
                    className="min-w-[36px] min-h-[36px] inline-flex items-center justify-center rounded text-[var(--text-secondary)] hover:text-[var(--foreground)] hover:bg-[var(--surface-card)] transition-colors cursor-pointer focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                  >
                    <CloseOutlined className="text-[10px]" />
                  </button>
                </Tooltip>
              )}
            </span>
          ))}
        </div>
      )}
    </section>
  );
}
