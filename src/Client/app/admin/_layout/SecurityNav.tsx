"use client";

import type { ReactNode } from "react";
import { AuditOutlined, KeyOutlined, SafetyOutlined, TeamOutlined } from "@ant-design/icons";
import { AdminSectionFilters } from "@/components/admin/ui/AdminSectionFilters";
import { useLanguage } from "@/contexts/LanguageContext";
import type { AdminAccess } from "./permissions";
import { securityLabel, securitySections, type SecuritySection } from "./security";

const icons = {
  users: <TeamOutlined />,
  roles: <SafetyOutlined />,
  permissions: <KeyOutlined />,
  "audit-logs": <AuditOutlined />,
};

export function SecurityNav({ access, activeKey, children, onBeforeNavigate }: {
  access: AdminAccess | null;
  activeKey: SecuritySection;
  children?: ReactNode;
  onBeforeNavigate?: (tab: { key: string; href: string }) => boolean;
}) {
  const { locale } = useLanguage();
  const tabs = securitySections(access, locale).map(tab => ({
    ...tab, compactLabel: tab.label, icon: icons[tab.key],
  }));

  return (
    <AdminSectionFilters label={securityLabel(locale)} tabs={tabs}
      activeKey={activeKey} onBeforeNavigate={onBeforeNavigate}>
      {children}
    </AdminSectionFilters>
  );
}
