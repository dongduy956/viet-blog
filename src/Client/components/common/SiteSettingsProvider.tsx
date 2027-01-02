"use client";

import { SWRConfig } from "swr";
import { PUBLIC_SETTINGS_PATH, type SiteSettingValue } from "@/services/siteSettings";

/** Gives the first render the settings loaded on the server, so the site name and logo do not flash their defaults. */
export function SiteSettingsProvider({ settings, children }: {
  settings?: SiteSettingValue[];
  children: React.ReactNode;
}) {
  return (
    <SWRConfig value={{ fallback: settings ? { [PUBLIC_SETTINGS_PATH]: { settings } } : {} }}>
      {children}
    </SWRConfig>
  );
}
