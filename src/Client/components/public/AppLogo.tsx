"use client";

import React from "react";
import Link from "next/link";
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
      {/* SVG Leaf Logo matching mockup */}
      <div
        className={`${iconSizes[size]} flex items-center justify-center text-[#235c52] group-hover:scale-105 transition-transform flex-shrink-0`}
      >
        <svg
          viewBox="0 0 36 36"
          fill="none"
          xmlns="http://www.w3.org/2000/svg"
          className="w-full h-full drop-shadow-2xs"
        >
          <path
            d="M8.5 28C6.5 24 5.5 18 10 11C14.5 4 23 4.5 28 6.5C31.5 8 32.5 13 30 18C27 24 21 28 8.5 28Z"
            fill="#235c52"
          />
          <path
            d="M8.5 28C13 25 18 20 22 13"
            stroke="#ffffff"
            strokeWidth="2"
            strokeLinecap="round"
          />
          <path
            d="M14 21C16.5 19.5 19 17.5 21 15"
            stroke="#ffffff"
            strokeWidth="1.5"
            strokeLinecap="round"
          />
          <path
            d="M17 26C19 23 23 20 27 19C29.5 18.5 30.5 16 30 14C29 10.5 24.5 11 22 13C18 16 15 21.5 17 26Z"
            fill="#34d399"
            opacity="0.9"
          />
        </svg>
      </div>

      <div className="flex flex-col justify-center min-w-0 flex-shrink">
        <span
          className={`${titleSizes[size]} text-slate-900 dark:text-white leading-tight group-hover:text-[#235c52] dark:group-hover:text-[#34d399] transition-colors truncate max-w-[140px] xs:max-w-none`}
        >
          {siteName}
        </span>
        {showSubtitle && (
          <span className="hidden sm:inline text-[11px] text-slate-500 dark:text-slate-400 font-normal tracking-normal leading-none mt-0.5 truncate">
            {tagline}
          </span>
        )}
      </div>
    </Link>
  );
};
