"use client";

import React from "react";
import { InboxOutlined } from "@ant-design/icons";

export interface AdminEmptyStateProps {
  icon?: React.ReactNode;
  title: string;
  description?: string;
  action?: React.ReactNode;
}

export function AdminEmptyState({
  icon,
  title,
  description,
  action,
}: AdminEmptyStateProps) {
  return (
    <div className="flex flex-col items-center justify-center text-center py-10 sm:py-14 px-4">
      <div className="mb-4 flex size-14 items-center justify-center rounded-2xl bg-(--primary-light) text-2xl text-primary-ink">
        {icon ?? <InboxOutlined />}
      </div>
      <p className="m-0 text-base font-semibold text-[var(--foreground)]">
        {title}
      </p>
      {description && (
        <p className="m-0 mt-1.5 max-w-sm text-sm text-[var(--text-secondary)] leading-relaxed">
          {description}
        </p>
      )}
      {action && <div className="mt-4">{action}</div>}
    </div>
  );
}
