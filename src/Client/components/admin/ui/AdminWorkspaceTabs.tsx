"use client";

import React from "react";
import Link from "next/link";
import type { AdminAccess } from "@/app/admin/_layout/permissions";
import { useLanguage } from "@/contexts/LanguageContext";
import {
  filterWorkspaceTabs,
  handleWorkspaceTabClick,
  type WorkspaceTabItem,
} from "./workspace";

export interface AdminWorkspaceTabsProps {
  tabs: WorkspaceTabItem[];
  activeKey: string;
  rightAction?: React.ReactNode;
  access?: AdminAccess | null;
  onBeforeNavigate?: (tab: WorkspaceTabItem) => boolean;
}

export function AdminWorkspaceTabs({
  tabs,
  activeKey,
  rightAction,
  access,
  onBeforeNavigate,
}: AdminWorkspaceTabsProps) {
  const { locale } = useLanguage();
  const visibleTabs =
    access !== undefined ? filterWorkspaceTabs(tabs, access) : tabs;

  if (visibleTabs.length === 0 && !rightAction) {
    return null;
  }

  return (
    <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2 border-b border-[var(--border-subtle)]">
      {visibleTabs.length > 0 && (
        <nav
          aria-label={
            locale === "vi" ? "Điều hướng khu vực làm việc" : "Workspace tabs"
          }
          className="flex max-w-full flex-wrap items-stretch gap-x-1 -mb-px max-sm:justify-between"
        >
          {visibleTabs.map((tab) => {
            const isActive = tab.key === activeKey;
            return (
              <Link
                key={tab.key}
                href={tab.href}
                aria-current={isActive ? "page" : undefined}
                onClick={(event) => {
                  handleWorkspaceTabClick(tab, event, onBeforeNavigate);
                }}
                className={`inline-flex items-center justify-center gap-2 min-h-11 px-1.5 sm:px-3 py-2 text-[13px] sm:text-sm rounded-t-lg border-b-[3px] transition-colors no-underline shrink-0 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399] ${
                  isActive
                    ? "border-[#235c52] dark:border-[#34d399] text-[#235c52] dark:text-[#34d399] font-semibold"
                    : "border-transparent text-[var(--text-secondary)] hover:text-[var(--foreground)] hover:border-[var(--border-subtle)] font-medium"
                }`}
              >
                {tab.compactLabel ? (
                  <><span className="sm:hidden">{tab.compactLabel}</span><span className="hidden sm:inline">{tab.label}</span></>
                ) : <span>{tab.label}</span>}
                {tab.badge !== undefined && (
                  <span
                    className={`hidden sm:inline-flex items-center rounded-md px-1.5 py-0.5 text-[11px] font-medium tabular-nums border ${
                      isActive
                        ? "bg-[var(--primary-light)] text-[#235c52] dark:text-[#34d399] border-[#235c52]/20 dark:border-[#34d399]/25"
                        : "bg-[var(--surface-muted)] text-[var(--text-secondary)] border-[var(--border-subtle)]"
                    }`}
                  >
                    {tab.badge}
                  </span>
                )}
              </Link>
            );
          })}
        </nav>
      )}

      {rightAction && (
        <div className="shrink-0 pb-2 sm:pb-1.5">{rightAction}</div>
      )}
    </div>
  );
}
