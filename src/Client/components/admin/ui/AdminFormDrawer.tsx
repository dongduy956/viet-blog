"use client";

import React from "react";
import { Button, Drawer } from "antd";
import { useLanguage } from "@/contexts/LanguageContext";

export interface AdminFormDrawerProps {
  open: boolean;
  title: string;
  subtitle?: string;
  width?: number | string;
  onClose: () => void;
  onSubmit?: () => void;
  okText?: string;
  cancelText?: string;
  loading?: boolean;
  submitDisabled?: boolean;
  destroyOnHidden?: boolean;
  footerExtra?: React.ReactNode;
  children: React.ReactNode;
}

export function AdminFormDrawer({
  open,
  title,
  subtitle,
  width = 500,
  onClose,
  onSubmit,
  okText,
  cancelText,
  loading = false,
  submitDisabled = false,
  destroyOnHidden = true,
  footerExtra,
  children,
}: AdminFormDrawerProps) {
  const { locale } = useLanguage();
  const isVi = locale === "vi";

  const resolvedOkText = okText ?? (isVi ? "Lưu" : "Save");
  const resolvedCancelText = cancelText ?? (isVi ? "Hủy" : "Cancel");
  const resolvedWidth =
    typeof width === "number" ? `min(${width}px, 100vw)` : width;

  const hasFooter = Boolean(onSubmit || footerExtra);

  return (
    <Drawer
      open={open}
      onClose={loading ? undefined : onClose}
      closable={!loading}
      mask={{ closable: !loading }}
      size={resolvedWidth}
      destroyOnHidden={destroyOnHidden}
      rootClassName="admin-form-drawer"
      title={
        <div className="min-w-0">
          <div className="text-lg font-bold text-[var(--foreground)] leading-snug">
            {title}
          </div>
          {subtitle && (
            <p className="m-0 mt-1 text-[13px] font-normal text-[var(--text-secondary)] leading-normal">
              {subtitle}
            </p>
          )}
        </div>
      }
      styles={{
        header: {
          padding: "16px 20px",
          borderBottom: "1px solid var(--border-subtle)",
          background: "var(--surface-card)",
        },
        body: {
          padding: "clamp(16px, 4vw, 24px)",
          background: "var(--surface-card)",
        },
        footer: hasFooter
          ? {
              padding: "12px 20px max(12px, env(safe-area-inset-bottom))",
              borderTop: "1px solid var(--border-subtle)",
              background: "var(--surface-muted)",
            }
          : undefined,
      }}
      footer={
        hasFooter ? (
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="min-w-0">{footerExtra}</div>
            <div className="flex items-center gap-2 ml-auto">
              <Button
                onClick={onClose}
                disabled={loading}
                className="!min-h-[44px] sm:!min-h-[36px] sm:!h-9 !rounded-lg !border-[var(--border-subtle)] !bg-[var(--surface-card)] !text-[var(--foreground)] text-xs font-medium"
              >
                {resolvedCancelText}
              </Button>
              {onSubmit && (
                <Button
                  type="primary"
                  onClick={onSubmit}
                  loading={loading}
                  disabled={submitDisabled}
                  className="!min-h-[44px] sm:!min-h-[36px] sm:!h-9 !rounded-lg !border-0 !bg-[#235c52] hover:!bg-[#1b4941] dark:!bg-[#2a6f63] dark:hover:!bg-[#358376] text-xs font-semibold text-white"
                >
                  {resolvedOkText}
                </Button>
              )}
            </div>
          </div>
        ) : null
      }
    >
      {children}
    </Drawer>
  );
}
