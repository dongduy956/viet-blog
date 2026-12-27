"use client";

import React from "react";

interface TableSkeletonProps {
  rows?: number;
  columns?: number;
  showHeader?: boolean;
}

export function TableSkeleton({
  rows = 6,
  showHeader = true,
}: TableSkeletonProps) {
  const rowList = Array.from({ length: rows }, (_, i) => i);

  return (
    <div className="w-full animate-pulse">
      {/* Skeleton Header */}
      {showHeader && (
        <div className="flex items-center px-3.5 py-2.5 bg-[var(--surface-muted)] border-b border-[var(--border-subtle)] gap-3">
          <div className="w-4 h-4 rounded bg-[var(--border-subtle)] flex-shrink-0" />
          <div className="w-10 h-3 rounded bg-[var(--border-subtle)] flex-shrink-0" />
          <div className="w-48 h-3 rounded bg-[var(--border-subtle)] flex-grow max-w-sm" />
          <div className="w-20 h-3 rounded bg-[var(--border-subtle)] hidden sm:block" />
          <div className="w-16 h-3 rounded bg-[var(--border-subtle)] hidden md:block" />
          <div className="w-20 h-3 rounded bg-[var(--border-subtle)] hidden lg:block" />
          <div className="w-16 h-3 rounded bg-[var(--border-subtle)] ml-auto flex-shrink-0" />
        </div>
      )}

      {/* Skeleton Body Rows */}
      <div className="divide-y divide-[var(--border-subtle)] bg-[var(--surface-card)]">
        {rowList.map((i) => (
          <div
            key={i}
            className="flex items-center px-3.5 py-2.5 gap-3"
          >
            {/* Checkbox */}
            <div className="w-4 h-4 rounded bg-[var(--surface-muted)] flex-shrink-0" />

            {/* ID */}
            <div className="w-8 h-3 rounded bg-[var(--surface-muted)] flex-shrink-0" />

            {/* Main Title + Subtitle */}
            <div className="flex flex-col gap-1.5 flex-grow max-w-sm">
              <div
                className="h-3.5 rounded bg-[var(--border-subtle)]"
                style={{ width: `${65 + (i % 3) * 15}%` }}
              />
              <div
                className="h-2.5 rounded bg-[var(--surface-muted)]"
                style={{ width: `${40 + (i % 2) * 20}%` }}
              />
            </div>

            {/* Status Pill */}
            <div className="w-16 h-5 rounded-md bg-[var(--surface-muted)] flex-shrink-0 hidden sm:block" />

            {/* Info column */}
            <div className="w-14 h-3 rounded bg-[var(--surface-muted)] flex-shrink-0 hidden md:block" />

            {/* Date */}
            <div className="w-20 h-3 rounded bg-[var(--surface-muted)] flex-shrink-0 hidden lg:block" />

            {/* Action Buttons */}
            <div className="flex items-center gap-1.5 ml-auto flex-shrink-0">
              <div className="w-7 h-7 rounded-md bg-[var(--surface-muted)]" />
              <div className="w-7 h-7 rounded-md bg-[var(--surface-muted)]" />
            </div>
          </div>
        ))}
      </div>
    </div>
  );
}

