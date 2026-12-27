import type { MenuProps } from "antd";
import {
  UserOutlined,
  SettingOutlined,
  LogoutOutlined,
  GlobalOutlined,
} from "@ant-design/icons";
import type { TranslationDictionary } from "@/locales/dictionary";
import { canAccessAdminPath, type AdminAccess } from "./permissions";

type MenuItem = Required<MenuProps>["items"][number];

export function getUserMenuItems(
  dict: TranslationDictionary,
  access?: AdminAccess | null,
): MenuItem[] {
  const items: MenuItem[] = [
    {
      key: "/admin/settings/profile",
      icon: <UserOutlined />,
      label: dict.admin.profile,
    },
    {
      key: "/ca-nhan",
      icon: <GlobalOutlined />,
      label: dict.admin.readerProfile,
    },
  ];

  if (canAccessAdminPath("/admin/settings/general", access ?? null)) {
    items.push({
      key: "/admin/settings/general",
      icon: <SettingOutlined />,
      label: dict.admin.generalSettings,
    });
  }

  items.push(
    { type: "divider" as const },
    {
      key: "logout",
      icon: <LogoutOutlined />,
      label: dict.admin.logout,
      danger: true,
    },
  );

  return items;
}

export const userMenuItems: MenuItem[] = [
  { key: "profile", icon: <UserOutlined />, label: "Profile" },
  { key: "settings", icon: <SettingOutlined />, label: "Settings" },
  { type: "divider" as const },
  { key: "logout", icon: <LogoutOutlined />, label: "Logout", danger: true },
];
