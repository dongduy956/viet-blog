import {
  ACTION_BITS,
  hasPermission,
  type AdminAccess,
} from "@/app/admin/_layout/permissions";
import type { Locale } from "@/locales/dictionary";
import { isTaxonomyPath, taxonomyLabel } from "@/app/admin/_layout/taxonomy";
import { audienceLabel, isAudiencePath } from "@/app/admin/_layout/audience";
import { isSecurityPath, securityLabel } from "@/app/admin/_layout/security";
import { reportLabel, reportsLabel } from "@/app/admin/_layout/reports";

export interface WorkspaceTabItem {
  key: string;
  href: string;
  label: string;
  compactLabel?: string;
  badge?: string | number;
  module?: string;
  actionBit?: number;
}

export interface AdminBreadcrumbItem {
  label: string;
  href?: string;
}

export function filterWorkspaceTabs(
  tabs: WorkspaceTabItem[],
  access: AdminAccess | null,
): WorkspaceTabItem[] {
  return tabs.filter((tab) => {
    if (!tab.module) return true;
    return hasPermission(
      access,
      tab.module,
      tab.actionBit ?? ACTION_BITS.read,
    );
  });
}

const ROUTE_LABELS: Record<string, { vi: string; en: string }> = {
  posts: { vi: "Bài viết", en: "Posts" },
  comments: { vi: "Bình luận", en: "Comments" },
  categories: { vi: "Chuyên mục", en: "Categories" },
  tags: { vi: "Thẻ từ khóa", en: "Tags" },
  series: { vi: "Chuỗi bài viết", en: "Series" },
  media: { vi: "Thư viện media", en: "Media Library" },
  "short-links": { vi: "Link rút gọn", en: "Short Links" },
  "newsletter-subscriptions": {
    vi: "Đăng ký bản tin",
    en: "Newsletter Subscribers",
  },
  "telegram-subscriptions": {
    vi: "Đăng ký Telegram",
    en: "Telegram Subscribers",
  },
  broadcasts: { vi: "Lịch sử gửi tin", en: "Broadcast History" },
  users: { vi: "Người dùng", en: "Users" },
  roles: { vi: "Vai trò", en: "Roles" },
  permissions: { vi: "Phân quyền", en: "Permissions" },
  settings: { vi: "Cài đặt", en: "Settings" },
  "audit-logs": { vi: "Nhật ký thao tác", en: "Audit log" },
  general: { vi: "Cài đặt chung", en: "General Settings" },
  profile: { vi: "Hồ sơ cá nhân", en: "My Profile" },
};

function labelForSegment(segment: string, locale: Locale): string {
  const entry = ROUTE_LABELS[segment];
  if (entry) return locale === "vi" ? entry.vi : entry.en;
  return segment
    .split("-")
    .map((part) => (part ? part[0].toUpperCase() + part.slice(1) : ""))
    .join(" ");
}

export function buildAdminBreadcrumbs(
  pathname: string,
  locale: Locale,
  canEditPosts = true,
): AdminBreadcrumbItem[] {
  const isVi = locale === "vi";
  const cleanPath = pathname.split(/[?#]/)[0].replace(/\/+$/, "");
  const segments = cleanPath.split("/").filter(Boolean);

  if (segments.length === 0 || segments[0] !== "admin") {
    return [{ label: "Admin" }];
  }

  const rest = segments.slice(1);
  if (rest.length === 0) {
    return [{ label: "Admin" }];
  }

  const items: AdminBreadcrumbItem[] = [{ label: "Admin", href: "/admin" }];
  const [section, second, third] = rest;

  if (isTaxonomyPath(cleanPath)) {
    items.push({ label: taxonomyLabel(locale) }, { label: labelForSegment(section, locale) });
    return items;
  }

  if (section === "reports") {
    items.push({ label: reportsLabel(locale) });
    if (second) items.push({ label: reportLabel(second, locale) ?? labelForSegment(second, locale) });
    return items;
  }

  if (section === "posts") {
    items.push({
      label: labelForSegment("posts", locale),
      href: second ? "/admin/posts" : undefined,
    });
    if (second === "new") {
      items.push({ label: isVi ? "Viết bài mới" : "New Post" });
    } else if (second === "trash") {
      items.push({ label: isVi ? "Thùng rác" : "Trash" });
    } else if (second) {
      const action = canEditPosts
        ? (isVi ? "Chỉnh sửa" : "Edit")
        : (isVi ? "Chi tiết" : "Details");
      items.push({ label: `${action} #${second}` });
    }
    return items;
  }
  if (isAudiencePath(cleanPath)) {
    items.push({ label: audienceLabel(locale) });
  }
  if (isSecurityPath(cleanPath)) {
    items.push({ label: securityLabel(locale) });
  }

  if (section === "short-links" && second) {
    items.push(
      { label: labelForSegment(section, locale), href: "/admin/short-links" },
      { label: isVi ? "Số liệu" : "Statistics" },
    );
    return items;
  }

  if (section === "broadcasts") {
    items.push({
      label: labelForSegment("broadcasts", locale),
      href: second ? "/admin/broadcasts" : undefined,
    });
    if (second) {
      items.push({
        label: `#${second}`,
        href: third ? `/admin/broadcasts/${second}` : undefined,
      });
    }
    if (third === "tracking") {
      items.push({ label: isVi ? "Hiệu suất" : "Performance" });
    } else if (third) {
      items.push({ label: labelForSegment(third, locale) });
    }
    return items;
  }

  if (section === "newsletter-subscriptions") {
    items.push({
      label: labelForSegment("newsletter-subscriptions", locale),
      href: second ? "/admin/newsletter-subscriptions" : undefined,
    });
    if (second === "broadcast") {
      items.push({ label: isVi ? "Soạn tin" : "Compose Broadcast" });
    } else if (second) {
      items.push({ label: labelForSegment(second, locale) });
    }
    return items;
  }

  if (section === "settings") {
    if (second) {
      items.push({ label: labelForSegment(second, locale) });
    } else {
      items.push({ label: labelForSegment("settings", locale) });
    }
    return items;
  }

  rest.forEach((segment, index) => {
    const isLast = index === rest.length - 1;
    const href = isLast
      ? undefined
      : `/admin/${rest.slice(0, index + 1).join("/")}`;
    items.push({ label: labelForSegment(segment, locale), href });
  });

  return items;
}

export function toggleSelectionKey<T extends string | number>(
  selected: T[],
  key: T,
  checked: boolean,
): T[] {
  if (checked) {
    return selected.includes(key) ? selected : [...selected, key];
  }
  return selected.filter((item) => item !== key);
}

export function handleWorkspaceTabClick(
  tab: WorkspaceTabItem,
  event: { preventDefault: () => void },
  onBeforeNavigate?: (tab: WorkspaceTabItem) => boolean,
): boolean {
  if (onBeforeNavigate && !onBeforeNavigate(tab)) {
    event.preventDefault();
    return false;
  }
  return true;
}
