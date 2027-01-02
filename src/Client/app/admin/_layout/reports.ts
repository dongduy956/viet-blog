import type { Locale } from "@/locales/dictionary";
import { canAccessAdminPath, type AdminAccess } from "./permissions";

const sections = [
  { key: "posts", vi: "Bài viết", en: "Posts" },
  { key: "comments", vi: "Bình luận", en: "Comments" },
  { key: "members", vi: "Thành viên", en: "Members" },
  { key: "broadcasts", vi: "Gửi tin", en: "Broadcasts" },
  { key: "short-links", vi: "Link rút gọn", en: "Short links" },
  { key: "media", vi: "Thư viện tệp", en: "File library" },
  { key: "system", vi: "Hệ thống", en: "System" },
] as const;

export type ReportSection = (typeof sections)[number]["key"];

export function reportsLabel(locale: Locale) {
  return locale === "vi" ? "Báo cáo" : "Reports";
}

export function reportLabel(key: string, locale: Locale) {
  return sections.find(section => section.key === key)?.[locale];
}

export function reportSections(access: AdminAccess | null, locale: Locale) {
  return sections.map(section => ({
    key: section.key,
    href: `/admin/reports/${section.key}`,
    label: section[locale],
  })).filter(({ href }) => canAccessAdminPath(href, access));
}
