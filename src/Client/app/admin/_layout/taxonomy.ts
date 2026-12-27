import type { Locale } from "@/locales/dictionary";
import { canAccessAdminPath, type AdminAccess } from "./permissions";

const sections = [
  { key: "categories", vi: "Chuyên mục", en: "Categories", short: "Chuyên mục" },
  { key: "tags", vi: "Thẻ từ khóa", en: "Tags", short: "Thẻ" },
  { key: "series", vi: "Chuỗi bài viết", en: "Series", short: "Chuỗi bài" },
] as const;

export type TaxonomyKind = (typeof sections)[number]["key"];

export function isTaxonomyPath(path: string) {
  return sections.some(({ key }) => path === `/admin/${key}`);
}

export function taxonomySections(access: AdminAccess | null, locale: Locale) {
  return sections.map(({ key, vi, en, short }) => ({
    key,
    href: `/admin/${key}`,
    label: locale === "vi" ? vi : en,
    compactLabel: locale === "vi" ? short : en,
  })).filter(({ href }) => canAccessAdminPath(href, access));
}

export function taxonomyLabel(locale: Locale) {
  return locale === "vi" ? "Phân loại" : "Taxonomy";
}
