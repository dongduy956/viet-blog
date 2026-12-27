"use client";

import {
  MailOutlined,
  SendOutlined,
  NotificationOutlined,
} from "@ant-design/icons";
import { type Locale } from "@/locales/dictionary";
import { useLanguage } from "@/contexts/LanguageContext";
import { AdminSectionFilters } from "./ui/AdminSectionFilters";
import { audienceLabel, audiencePaths } from "@/app/admin/_layout/audience";

export type HubTabKey = keyof typeof audiencePaths;

interface CommunicationHubNavProps {
  activeKey: HubTabKey;
  children: React.ReactNode;
  canReadSubscribers?: boolean;
}

export function getCommunicationHubTabs(
  canReadSubscribers: boolean,
  locale: Locale,
) {
  if (!canReadSubscribers) return [];
  const english = locale === "en";
  return [
    {
      key: "newsletter",
      href: audiencePaths.newsletter,
      icon: <MailOutlined />,
      label: english ? "Newsletter Subscribers" : "Đăng ký bản tin",
      compactLabel: "Email",
    },
    {
      key: "telegram",
      href: audiencePaths.telegram,
      icon: <SendOutlined />,
      label: english ? "Telegram Subscribers" : "Đăng ký Telegram",
      compactLabel: "Telegram",
    },
    {
      key: "broadcasts",
      href: audiencePaths.broadcasts,
      icon: <NotificationOutlined />,
      label: english ? "Broadcast History" : "Lịch sử gửi tin",
      compactLabel: english ? "History" : "Lịch sử gửi",
    },
  ];
}

export function CommunicationHubNav({
  activeKey,
  children,
  canReadSubscribers = true,
}: CommunicationHubNavProps) {
  const { locale } = useLanguage();
  const tabs = getCommunicationHubTabs(canReadSubscribers, locale);

  return (
    <AdminSectionFilters label={audienceLabel(locale)} tabs={tabs} activeKey={activeKey}>
      {children}
    </AdminSectionFilters>
  );
}

