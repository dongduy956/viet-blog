"use client";

import React from "react";

export type AdminStatusTone =
  | "success"
  | "warning"
  | "danger"
  | "info"
  | "neutral";

export interface AdminStatusBadgeProps {
  tone: AdminStatusTone;
  label: string;
}

const TONE_STYLES: Record<AdminStatusTone, { badge: string; dot: string }> = {
  success: {
    badge:
      "bg-emerald-50/90 text-[#235c52] border-emerald-200/80 dark:bg-emerald-950/50 dark:text-[#34d399] dark:border-emerald-800/60",
    dot: "bg-[#235c52] dark:bg-[#34d399]",
  },
  warning: {
    badge:
      "bg-amber-50/90 text-amber-800 border-amber-200/80 dark:bg-amber-950/40 dark:text-amber-300 dark:border-amber-800/60",
    dot: "bg-amber-500 dark:bg-amber-400",
  },
  danger: {
    badge:
      "bg-rose-50/90 text-rose-700 border-rose-200/80 dark:bg-rose-950/40 dark:text-rose-300 dark:border-rose-800/60",
    dot: "bg-rose-500 dark:bg-rose-400",
  },
  info: {
    badge:
      "bg-sky-50/90 text-sky-700 border-sky-200/80 dark:bg-sky-950/40 dark:text-sky-300 dark:border-sky-800/60",
    dot: "bg-sky-500 dark:bg-sky-400",
  },
  neutral: {
    badge:
      "bg-[var(--surface-muted)] text-[var(--text-secondary)] border-[var(--border-subtle)]",
    dot: "bg-slate-400 dark:bg-slate-500",
  },
};

export function AdminStatusBadge({ tone, label }: AdminStatusBadgeProps) {
  const styles = TONE_STYLES[tone];
  return (
    <span
      className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs font-medium leading-tight whitespace-nowrap ${styles.badge}`}
    >
      <span className={`h-1.5 w-1.5 rounded-full shrink-0 ${styles.dot}`} />
      <span>{label}</span>
    </span>
  );
}
