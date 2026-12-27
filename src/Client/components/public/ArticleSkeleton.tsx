"use client";

import React from "react";

export function ArticleSkeleton() {
  return (
    <div className="max-w-4xl mx-auto px-4 py-8 sm:py-12 animate-pulse space-y-8">
      {/* Breadcrumb line */}
      <div className="flex items-center gap-2">
        <div className="w-16 h-3 rounded bg-slate-200 dark:bg-slate-800" />
        <div className="w-4 h-3 rounded bg-slate-100 dark:bg-slate-800/60" />
        <div className="w-28 h-3 rounded bg-slate-200 dark:bg-slate-800" />
      </div>

      {/* Article Header */}
      <div className="space-y-4">
        <div className="w-24 h-6 rounded-full bg-slate-200 dark:bg-slate-800" />
        <div className="h-8 sm:h-10 rounded bg-slate-200/90 dark:bg-slate-800/90 w-11/12" />
        <div className="h-8 sm:h-10 rounded bg-slate-200/80 dark:bg-slate-800/80 w-3/4" />

        {/* Author meta bar */}
        <div className="flex items-center gap-3 pt-2">
          <div className="w-10 h-10 rounded-full bg-slate-200 dark:bg-slate-800" />
          <div className="space-y-1.5">
            <div className="w-28 h-3.5 rounded bg-slate-200 dark:bg-slate-800" />
            <div className="w-36 h-2.5 rounded bg-slate-100 dark:bg-slate-800/60" />
          </div>
        </div>
      </div>

      {/* Hero Cover Image */}
      <div className="w-full h-64 sm:h-80 md:h-96 rounded-2xl bg-slate-200/70 dark:bg-slate-800/70" />

      {/* Paragraphs */}
      <div className="space-y-4 pt-4">
        <div className="h-4 rounded bg-slate-200/80 dark:bg-slate-800/80 w-full" />
        <div className="h-4 rounded bg-slate-200/80 dark:bg-slate-800/80 w-11/12" />
        <div className="h-4 rounded bg-slate-200/80 dark:bg-slate-800/80 w-4/5" />
        <div className="h-4 rounded bg-slate-200/80 dark:bg-slate-800/80 w-full" />
        <div className="h-28 rounded-xl bg-slate-100 dark:bg-slate-800/50 w-full my-6" />
        <div className="h-4 rounded bg-slate-200/80 dark:bg-slate-800/80 w-5/6" />
        <div className="h-4 rounded bg-slate-200/80 dark:bg-slate-800/80 w-3/4" />
      </div>
    </div>
  );
}
