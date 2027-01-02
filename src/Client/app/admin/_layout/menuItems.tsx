import {
  BarChartOutlined,
  DashboardOutlined,
  FileTextOutlined,
  PictureOutlined,
  SettingOutlined,
  SafetyOutlined,
  FolderOutlined,
  NotificationOutlined,
  CommentOutlined,
  LinkOutlined,
} from "@ant-design/icons";
import type { MenuProps } from "antd";
import { canAccessAdminPath, type AdminAccess } from "./permissions";
import { Locale } from "@/locales/dictionary";
import { isTaxonomyPath, taxonomyLabel, taxonomySections } from "./taxonomy";
import { isSecurityPath, securityLabel, securitySections } from "./security";
import { audienceLabel, audiencePaths, isAudiencePath } from "./audience";
import { reportSections, reportsLabel } from "./reports";

type MenuItem = Required<MenuProps>["items"][number];

export interface AdminCommandItem {
  key: string;
  label: string;
  group: string;
  href: string;
  keywords: string;
}

const SETTINGS_ROUTES = ["/admin/settings/general", "/admin/settings/profile"] as const;

const compact = (items: MenuItem[]) => items.filter(Boolean) as MenuItem[];

const routeItem = (
  access: AdminAccess | null,
  item: Exclude<MenuItem, null>,
): MenuItem => {
  const key = "key" in item ? item.key : undefined;
  return typeof key === "string" &&
    key.startsWith("/admin") &&
    !canAccessAdminPath(key, access)
    ? null
    : item;
};

const firstPermittedPath = (
  access: AdminAccess | null,
  candidates: readonly string[],
): string | null => {
  for (const path of candidates) {
    if (canAccessAdminPath(path, access)) {
      return path;
    }
  }
  return null;
};

function reportsItem(access: AdminAccess | null, locale: Locale, collapsed = false): MenuItem {
  const label = reportsLabel(locale);
  const children = reportSections(access, locale).map(section => ({ key: section.href, label: section.label }));
  return children.length ? {
    key: "reports",
    icon: <BarChartOutlined />,
    label,
    // The narrow menu shows only an icon, so its pop-up needs the name as a heading.
    children: collapsed ? [{ key: "reports-heading", type: "group", label, children }] : children,
  } : null;
}

function securityItem(access: AdminAccess | null, locale: Locale): MenuItem {
  const target = securitySections(access, locale)[0];
  return target ? {
    key: target.href,
    icon: <SafetyOutlined />,
    label: securityLabel(locale),
    style: { fontSize: 13, letterSpacing: "-0.2px" },
  } : null;
}

function audienceItem(access: AdminAccess | null, locale: Locale): MenuItem {
  return routeItem(access, {
    key: audiencePaths.newsletter,
    icon: <NotificationOutlined />,
    label: audienceLabel(locale),
  });
}

function taxonomyItem(access: AdminAccess | null, locale: Locale): MenuItem {
  const target = taxonomySections(access, locale)[0];
  return target ? {
    key: target.href,
    icon: <FolderOutlined />,
    label: taxonomyLabel(locale),
  } : null;
}

export function getMenuItems(access: AdminAccess | null, locale: Locale = "vi"): MenuItem[] {
  const isVi = locale === "vi";

  const contentItems = compact([
    routeItem(access, {
      key: "/admin/posts",
      icon: <FileTextOutlined />,
      label: isVi ? "Bài viết" : "Posts",
    }),
    routeItem(access, {
      key: "/admin/comments",
      icon: <CommentOutlined />,
      label: isVi ? "Bình luận" : "Comments",
    }),
    taxonomyItem(access, locale),
    routeItem(access, {
      key: "/admin/media",
      icon: <PictureOutlined />,
      label: isVi ? "Thư viện media" : "Media Library",
    }),
    routeItem(access, {
      key: "/admin/short-links",
      icon: <LinkOutlined />,
      label: isVi ? "Link rút gọn" : "Short Links",
    }),
    audienceItem(access, locale),
  ]);

  const items = compact([
    {
      key: "/admin",
      icon: <DashboardOutlined />,
      label: isVi ? "Tổng quan" : "Dashboard",
    },
    reportsItem(access, locale),
  ]);

  if (contentItems.length > 0) {
    items.push({
      key: "content-group",
      type: "group",
      label: isVi ? "Quản Lý Nội Dung" : "Content Management",
      children: contentItems,
    });
  }

  items.push({
    key: "system-group",
    type: "group",
    label: isVi ? "Hệ Thống" : "System",
    children: compact([
      securityItem(access, locale),
      {
        key: "settings",
        icon: <SettingOutlined />,
        label: isVi ? "Cấu hình hệ thống" : "Settings",
        children: compact([
          routeItem(access, {
            key: "/admin/settings/general",
            label: isVi ? "Cài đặt chung" : "General Settings",
          }),
          { key: "/admin/settings/profile", label: isVi ? "Hồ sơ cá nhân" : "Personal Profile" },
        ]),
      },
    ]),
  });

  return items;
}

export function getRailMenuItems(access: AdminAccess | null, locale: Locale = "vi"): MenuItem[] {
  const isVi = locale === "vi";
  const settingsTarget = firstPermittedPath(access, SETTINGS_ROUTES);

  return compact([
    {
      key: "/admin",
      icon: <DashboardOutlined />,
      label: isVi ? "Tổng quan" : "Dashboard",
    },
    reportsItem(access, locale, true),
    routeItem(access, {
      key: "/admin/posts",
      icon: <FileTextOutlined />,
      label: isVi ? "Bài viết" : "Posts",
    }),
    routeItem(access, {
      key: "/admin/comments",
      icon: <CommentOutlined />,
      label: isVi ? "Bình luận" : "Comments",
    }),
    taxonomyItem(access, locale),
    routeItem(access, {
      key: "/admin/media",
      icon: <PictureOutlined />,
      label: isVi ? "Thư viện media" : "Media Library",
    }),
    routeItem(access, {
      key: "/admin/short-links",
      icon: <LinkOutlined />,
      label: isVi ? "Link rút gọn" : "Short Links",
    }),
    audienceItem(access, locale),
    securityItem(access, locale),
    settingsTarget
      ? {
          key: settingsTarget,
          icon: <SettingOutlined />,
          label: isVi ? "Cài đặt" : "Settings",
        }
      : null,
  ]);
}

export function getAdminCommandItems(
  access: AdminAccess | null,
  locale: Locale = "vi",
): AdminCommandItem[] {
  const isVi = locale === "vi";
  const quickGroup = isVi ? "Tác vụ nhanh" : "Quick actions";
  const pagesGroup = isVi ? "Trang quản trị" : "Admin pages";

  const candidates: AdminCommandItem[] = [
    {
      key: "action-new-post",
      label: isVi ? "Viết bài mới" : "New Post",
      group: quickGroup,
      href: "/admin/posts/new",
      keywords: "new post viet bai moi create article compose",
    },
    {
      key: "action-compose-broadcast",
      label: isVi ? "Soạn tin" : "Compose broadcast",
      group: quickGroup,
      href: "/admin/newsletter-subscriptions/broadcast",
      keywords: "compose broadcast soan tin gui email telegram newsletter",
    },
    {
      key: "page-dashboard",
      label: isVi ? "Tổng quan" : "Dashboard",
      group: pagesGroup,
      href: "/admin",
      keywords: "dashboard tong quan overview home analytics",
    },
    ...reportSections(access, locale).map(({ key, href, label }) => ({
      key: `report-${key}`,
      label: `${reportsLabel(locale)}: ${label}`,
      group: pagesGroup,
      href,
      keywords: `reports bao cao thong ke analytics ${key}`,
    })),
    {
      key: "page-posts",
      label: isVi ? "Bài viết" : "Posts",
      group: pagesGroup,
      href: "/admin/posts",
      keywords: "posts bai viet articles editorial",
    },
    {
      key: "page-comments",
      label: isVi ? "Bình luận" : "Comments",
      group: pagesGroup,
      href: "/admin/comments",
      keywords: "comments binh luan moderation spam",
    },
    {
      key: "page-categories",
      label: isVi ? "Chuyên mục" : "Categories",
      group: pagesGroup,
      href: "/admin/categories",
      keywords: "categories chuyen muc taxonomy phan loai",
    },
    {
      key: "page-tags",
      label: isVi ? "Thẻ từ khóa" : "Tags",
      group: pagesGroup,
      href: "/admin/tags",
      keywords: "tags the tu khoa taxonomy phan loai",
    },
    {
      key: "page-series",
      label: isVi ? "Chuỗi bài viết" : "Series",
      group: pagesGroup,
      href: "/admin/series",
      keywords: "series chuoi bai viet roadmap taxonomy phan loai",
    },
    {
      key: "page-media",
      label: isVi ? "Thư viện media" : "Media Library",
      group: pagesGroup,
      href: "/admin/media",
      keywords: "media thu vien anh upload files images",
    },
    {
      key: "page-short-links",
      label: isVi ? "Link rút gọn" : "Short Links",
      group: pagesGroup,
      href: "/admin/short-links",
      keywords: "short links link rut gon ngan qr utm mat khau campaign chien dich",
    },
    {
      key: "page-newsletter",
      label: isVi ? "Đăng ký bản tin" : "Newsletter Subscribers",
      group: pagesGroup,
      href: "/admin/newsletter-subscriptions",
      keywords: "newsletter dang ky ban tin email subscribers doc gia phat tin",
    },
    {
      key: "page-telegram",
      label: isVi ? "Đăng ký Telegram" : "Telegram Subscribers",
      group: pagesGroup,
      href: "/admin/telegram-subscriptions",
      keywords: "telegram bot subscribers dang ky",
    },
    {
      key: "page-broadcasts",
      label: isVi ? "Lịch sử gửi tin" : "Broadcast History",
      group: pagesGroup,
      href: "/admin/broadcasts",
      keywords: "broadcasts lich su phat tin campaigns tracking",
    },
    {
      key: "page-users",
      label: isVi ? "Người dùng" : "Users",
      group: pagesGroup,
      href: "/admin/users",
      keywords: "users nguoi dung authors accounts bao mat security",
    },
    {
      key: "page-roles",
      label: isVi ? "Vai trò" : "Roles",
      group: pagesGroup,
      href: "/admin/roles",
      keywords: "roles vai tro nhom quyen bao mat security",
    },
    {
      key: "page-permissions",
      label: isVi ? "Phân quyền" : "Permissions Matrix",
      group: pagesGroup,
      href: "/admin/permissions",
      keywords: "permissions phan quyen matrix rbac bao mat security",
    },
    {
      key: "page-audit-logs",
      label: isVi ? "Nhật ký thao tác" : "Audit log",
      group: pagesGroup,
      href: "/admin/audit-logs",
      keywords: "audit log nhat ky thao tac lich su ai da sua history bao mat security",
    },
    {
      key: "page-trash",
      label: isVi ? "Thùng rác bài viết" : "Deleted posts",
      group: pagesGroup,
      href: "/admin/posts/trash",
      keywords: "trash deleted posts thung rac bai viet da xoa khoi phuc restore",
    },
    {
      key: "page-settings-general",
      label: isVi ? "Cài đặt chung" : "General Settings",
      group: pagesGroup,
      href: "/admin/settings/general",
      keywords: "settings general cai dat chung site config",
    },
    {
      key: "page-settings-profile",
      label: isVi ? "Hồ sơ cá nhân" : "Personal Profile",
      group: pagesGroup,
      href: "/admin/settings/profile",
      keywords: "profile ho so ca nhan account avatar",
    },
  ];

  return candidates.filter((item) => canAccessAdminPath(item.href, access));
}

export function resolveSelectedMenuKey(pathname: string, access?: AdminAccess | null): string {
  const clean = pathname.split(/[?#]/)[0].replace(/\/+$/, "") || "/admin";
  if (access !== undefined && isTaxonomyPath(clean)) {
    return taxonomySections(access, "vi")[0]?.href ?? clean;
  }
  if (access !== undefined && isSecurityPath(clean)) {
    return securitySections(access, "vi")[0]?.href ?? clean;
  }
  if (clean.startsWith("/admin/posts/")) return "/admin/posts";
  if (clean.startsWith("/admin/short-links/")) return "/admin/short-links";
  if (isAudiencePath(clean)) return audiencePaths.newsletter;
  if (clean === "/admin/profile") return "/admin/settings/profile";
  return clean;
}

export function resolveSelectedRailKey(pathname: string, railItems: MenuItem[]): string {
  const baseKey = resolveSelectedMenuKey(pathname);
  const railKeys = new Set(
    railItems
      .map((item) => (item && "key" in item && typeof item.key === "string" ? item.key : ""))
      .filter(Boolean),
  );

  if (railKeys.has(baseKey)) return baseKey;

  if (isTaxonomyPath(baseKey)) {
    return [...railKeys].find(isTaxonomyPath) ?? baseKey;
  }
  if (isSecurityPath(baseKey)) {
    return [...railKeys].find(isSecurityPath) ?? baseKey;
  }
  if (SETTINGS_ROUTES.some((route) => baseKey === route)) {
    return SETTINGS_ROUTES.find((route) => railKeys.has(route)) ?? baseKey;
  }

  return baseKey;
}
