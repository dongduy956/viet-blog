"use client";

import React from "react";

export function CardSkeleton() {
  return (
    <div className="rounded-2xl border border-slate-200/80 dark:border-slate-800 bg-white dark:bg-[#111827] overflow-hidden shadow-xs animate-pulse flex flex-col">
      {/* Cover Image Placeholder */}
      <div className="h-48 w-full bg-slate-200/80 dark:bg-slate-800/80" />

      {/* Card Content */}
      <div className="p-5 flex-1 flex flex-col justify-between space-y-4">
        <div className="space-y-2.5">
          {/* Tag & Reading Time */}
          <div className="flex items-center justify-between">
            <div className="w-20 h-4 rounded-full bg-slate-100 dark:bg-slate-800" />
            <div className="w-12 h-3 rounded bg-slate-100 dark:bg-slate-800" />
          </div>

          {/* Title Lines */}
          <div className="h-4.5 rounded bg-slate-200/80 dark:bg-slate-800/80 w-5/6" />
          <div className="h-4.5 rounded bg-slate-200/80 dark:bg-slate-800/80 w-3/4" />

          {/* Summary Line */}
          <div className="h-3 rounded bg-slate-100 dark:bg-slate-800 w-full pt-1" />
          <div className="h-3 rounded bg-slate-100 dark:bg-slate-800 w-4/5" />
        </div>

        {/* Footer: Author & Date */}
        <div className="flex items-center justify-between pt-3 border-t border-slate-100 dark:border-slate-800">
          <div className="flex items-center gap-2">
            <div className="w-6 h-6 rounded-full bg-slate-200 dark:bg-slate-800" />
            <div className="w-20 h-3 rounded bg-slate-100 dark:bg-slate-800" />
          </div>
          <div className="w-16 h-3 rounded bg-slate-100 dark:bg-slate-800" />
        </div>
      </div>
    </div>
  );
}
