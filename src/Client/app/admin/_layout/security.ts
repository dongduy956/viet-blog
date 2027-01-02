import type { Locale } from "@/locales/dictionary";
import { canAccessAdminPath, type AdminAccess } from "./permissions";

const sections = [
  { key: "users", vi: "Người dùng", en: "Users" },
  { key: "roles", vi: "Vai trò", en: "Roles" },
  { key: "permissions", vi: "Phân quyền", en: "Permissions" },
  { key: "audit-logs", vi: "Nhật ký thao tác", en: "Audit log" },
] as const;

export type SecuritySection = (typeof sections)[number]["key"];

export function securityLabel(locale: Locale) {
  return locale === "vi" ? "Bảo mật & phân quyền" : "Security & access";
}

export function isSecurityPath(path: string) {
  return sections.some(({ key }) => path === `/admin/${key}`);
}

export function securitySections(access: AdminAccess | null, locale: Locale) {
  return sections.map(({ key, vi, en }) => ({
    key,
    href: `/admin/${key}`,
    label: locale === "vi" ? vi : en,
  })).filter(({ href }) => canAccessAdminPath(href, access));
}
