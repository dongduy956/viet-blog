"use client";

import React from "react";

interface TopLoadingBarProps {
  isLoading?: boolean;
}

export function TopLoadingBar({ isLoading = true }: TopLoadingBarProps) {
  if (!isLoading) return null;

  return (
    <div className="fixed top-0 left-0 right-0 h-0.5 z-[99999] pointer-events-none overflow-hidden bg-emerald-100/40 dark:bg-emerald-950/40">
      <div className="h-full w-full bg-[#2d6a4f] dark:bg-emerald-500 animate-[pulse_1.5s_ease-in-out_infinite]" />
    </div>
  );
}

