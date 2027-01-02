"use client";

import React from "react";
import Link from "next/link";
import { SiteMark } from "@/components/common/SiteMark";
import { useSiteSettings } from "@/services/settingsService";

interface AppLogoProps {
  className?: string;
  showSubtitle?: boolean;
  size?: "small" | "medium" | "large";
}

export const AppLogo: React.FC<AppLogoProps> = ({
  className = "",
  showSubtitle = true,
  size = "medium",
}) => {
  const { siteName, tagline } = useSiteSettings();
  const iconSizes = {
    small: "w-6 h-6",
    medium: "w-8 h-8",
    large: "w-10 h-10",
  };

  const titleSizes = {
    small: "text-base font-bold",
    medium: "text-xl font-bold tracking-tight",
    large: "text-2xl font-extrabold tracking-tight",
  };

  return (
    <Link
      href="/"
      className={`inline-flex items-center gap-2.5 group cursor-pointer no-underline select-none flex-shrink-0 ${className}`}
    >
      <SiteMark
        className={`${iconSizes[size]} group-hover:scale-105 transition-transform flex-shrink-0`}
      />

      <div className="flex flex-col justify-center min-w-0 flex-shrink">
        <span
          className={`${titleSizes[size]} text-slate-900 dark:text-white leading-tight group-hover:text-[#235c52] dark:group-hover:text-[#34d399] transition-colors truncate max-w-[140px] xs:max-w-none`}
        >
          {siteName}
        </span>
        {showSubtitle && tagline && (
          <span className="hidden sm:inline text-[11px] text-slate-500 dark:text-slate-400 font-normal tracking-normal leading-snug truncate">
            {tagline}
          </span>
        )}
      </div>
    </Link>
  );
};
