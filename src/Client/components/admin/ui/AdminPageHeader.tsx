"use client";

import React from "react";
import Link from "next/link";
import { ArrowLeftOutlined } from "@ant-design/icons";

export interface AdminPageHeaderProps {
  title: string;
  subtitle?: string;
  count?: number;
  countLabel?: string;
  actions?: React.ReactNode;
  backHref?: string;
  backLabel?: string;
}

export function AdminPageHeader({
  title,
  subtitle,
  count,
  countLabel,
  actions,
  backHref,
  backLabel,
}: AdminPageHeaderProps) {
  return (
    <header className="flex min-w-0 flex-wrap items-center justify-between gap-x-5 gap-y-4 py-1">
      <div className="min-w-0 grow basis-72">
        {backHref && (
          <div className="mb-1.5">
            <Link
              href={backHref}
              className="inline-flex items-center gap-1.5 min-h-[36px] rounded-md px-1 -ml-1 text-xs font-medium text-[var(--text-secondary)] hover:text-[#235c52] dark:hover:text-[#34d399] transition-colors no-underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
            >
              <ArrowLeftOutlined className="text-[11px]" />
              <span>{backLabel ?? title}</span>
            </Link>
          </div>
        )}
        <div className="flex flex-wrap items-center gap-2.5">
          <h1 className="m-0 text-2xl sm:text-[28px] font-bold tracking-tight wrap-anywhere text-[var(--foreground)] leading-snug">
            {title}
          </h1>
          {typeof count === "number" && (
            <span className="inline-flex items-center gap-1 rounded-full bg-(--primary-light) px-2.5 py-1 text-xs font-medium text-primary-ink tabular-nums">
              <span className="font-semibold">
                {count}
              </span>
              {countLabel && <span>{countLabel}</span>}
            </span>
          )}
        </div>
        {subtitle && (
          <p className="m-0 mt-1.5 text-sm text-text-secondary leading-relaxed">
            {subtitle}
          </p>
        )}
      </div>

      {actions && (
        <div className="admin-actions flex max-w-full flex-wrap items-center gap-2 max-sm:w-full">
          {actions}
        </div>
      )}
    </header>
  );
}
