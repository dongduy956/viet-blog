"use client";

import { useSyncExternalStore } from "react";

export const REPORT_DAYS = [7, 14, 30, 90] as const;

const DEFAULT_DAYS = 30;
const STORAGE_KEY = "vietblog_report_days";
const listeners = new Set<() => void>();
let current: number | undefined;

function readDays() {
  if (current === undefined) {
    try {
      const saved = Number(window.sessionStorage.getItem(STORAGE_KEY));
      current = REPORT_DAYS.find(days => days === saved) ?? DEFAULT_DAYS;
    } catch {
      // Some private modes refuse storage.
      current = DEFAULT_DAYS;
    }
  }
  return current;
}

function setReportDays(days: number) {
  current = days;
  try {
    window.sessionStorage.setItem(STORAGE_KEY, String(days));
  } catch {
    // The choice still lasts until the page is reloaded.
  }
  listeners.forEach(listener => listener());
}

function subscribe(listener: () => void) {
  listeners.add(listener);
  return () => void listeners.delete(listener);
}

/** The chosen period stays the same while moving between reports and after a reload. */
export function useReportDays() {
  return [useSyncExternalStore(subscribe, readDays, () => DEFAULT_DAYS), setReportDays] as const;
}
