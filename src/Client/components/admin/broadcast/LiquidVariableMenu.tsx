"use client";

import { useMemo } from "react";
import { Button, Dropdown, type MenuProps } from "antd";
import {
  BranchesOutlined,
  CodeOutlined,
  DownOutlined,
  NotificationOutlined,
  UserOutlined,
} from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { LIQUID_SNIPPET_GROUPS } from "./emailTemplates";

interface LiquidVariableMenuProps {
  onInsert: (snippet: string) => void;
  disabled?: boolean;
  buttonLabel?: string;
  size?: "small" | "middle";
}

const GROUP_ICONS = {
  recipient: <UserOutlined className="text-[#235c52] dark:text-emerald-400" />,
  broadcast: <NotificationOutlined className="text-sky-600 dark:text-sky-400" />,
  logic: <BranchesOutlined className="text-amber-600 dark:text-amber-400" />,
} as const;

export function LiquidVariableMenu({
  onInsert,
  disabled = false,
  buttonLabel,
  size = "small",
}: LiquidVariableMenuProps) {
  const { locale, dict } = useLanguage();
  const isEn = locale === "en";
  const t = dict.broadcastCompose;

  const menuItems = useMemo<MenuProps["items"]>(
    () =>
      LIQUID_SNIPPET_GROUPS.map((group) => ({
        key: group.key,
        type: "group",
        label: (
          <span className="inline-flex items-center gap-1.5 text-[11px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400">
            {GROUP_ICONS[group.key]}
            <span>{isEn ? group.titleEn : group.titleVi}</span>
          </span>
        ),
        children: group.items.map((item) => ({
          key: item.value,
          label: (
            <div className="flex items-center justify-between gap-4 py-0.5 min-w-[260px]">
              <div className="min-w-0">
                <div className="text-xs font-semibold text-slate-800 dark:text-slate-100">
                  {isEn ? item.labelEn : item.labelVi}
                </div>
                <div className="text-[11px] text-slate-400">
                  {isEn ? item.descEn : item.descVi}
                </div>
              </div>
              <code className="shrink-0 rounded bg-emerald-50 px-1.5 py-0.5 font-mono text-[11px] text-[#235c52] dark:bg-emerald-950/60 dark:text-emerald-400">
                {item.value.length > 26 ? "{% if ... %}" : item.value}
              </code>
            </div>
          ),
        })),
      })),
    [isEn],
  );

  return (
    <Dropdown
      trigger={["click"]}
      disabled={disabled}
      menu={{
        items: menuItems,
        onClick: ({ key }) => onInsert(String(key)),
      }}
      placement="bottomRight"
    >
      <Button
        type="default"
        size={size}
        disabled={disabled}
        onMouseDown={(event) => event.preventDefault()}
        className="!inline-flex !items-center !gap-1.5 !rounded-lg !border-slate-200 dark:!border-slate-700 !text-xs !font-medium !text-slate-700 dark:!text-slate-200 hover:!border-[#235c52] hover:!text-[#235c52] dark:hover:!border-emerald-500 dark:hover:!text-emerald-400"
      >
        <CodeOutlined className="text-xs text-[#235c52] dark:text-emerald-400" />
        <span>{buttonLabel ?? t.insertVariable}</span>
        <DownOutlined className="!text-[10px] opacity-60" />
      </Button>
    </Dropdown>
  );
}
