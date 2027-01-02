"use client";

import { useState } from "react";
import { MediaImage } from "@/components/common/MediaImage";
import { useSiteSettings } from "@/services/settingsService";

/** The logo from the general settings, or the leaf when there is none or it cannot be loaded. */
export function SiteMark({ className = "w-5 h-5" }: { className?: string }) {
  const { logoUrl } = useSiteSettings();
  const [brokenUrl, setBrokenUrl] = useState("");

  if (logoUrl && logoUrl !== brokenUrl) {
    return (
      <MediaImage src={logoUrl} width={40} height={40} alt="" onError={() => setBrokenUrl(logoUrl)}
        className={`${className} object-contain`} />
    );
  }

  return (
    <svg viewBox="0 0 36 36" fill="none" xmlns="http://www.w3.org/2000/svg" className={className} aria-hidden="true">
      <path
        d="M8.5 28C6.5 24 5.5 18 10 11C14.5 4 23 4.5 28 6.5C31.5 8 32.5 13 30 18C27 24 21 28 8.5 28Z"
        fill="#235c52"
      />
      <path d="M8.5 28C13 25 18 20 22 13" stroke="#ffffff" strokeWidth="2" strokeLinecap="round" />
      <path d="M14 21C16.5 19.5 19 17.5 21 15" stroke="#ffffff" strokeWidth="1.5" strokeLinecap="round" />
      <path
        d="M17 26C19 23 23 20 27 19C29.5 18.5 30.5 16 30 14C29 10.5 24.5 11 22 13C18 16 15 21.5 17 26Z"
        fill="#34d399"
        opacity="0.9"
      />
    </svg>
  );
}
