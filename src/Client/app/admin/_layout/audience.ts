import type { Locale } from "@/locales/dictionary";

export const audiencePaths = {
  newsletter: "/admin/newsletter-subscriptions",
  telegram: "/admin/telegram-subscriptions",
  broadcasts: "/admin/broadcasts",
} as const;

export function isAudiencePath(path: string) {
  return Object.values(audiencePaths).some((href) => path === href || path.startsWith(href + "/"));
}

export function audienceLabel(locale: Locale) {
  return locale === "vi" ? "Độc giả & phát tin" : "Audience & broadcasts";
}
