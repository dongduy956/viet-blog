"use client";

import React from "react";
import { Checkbox, Table, type TableColumnsType, type TableProps } from "antd";
import {
  CursorPagination,
  type CursorPaginationProps,
} from "@/components/admin/CursorPagination";
import { TableSkeleton } from "@/components/admin/TableSkeleton";
import { useLanguage } from "@/contexts/LanguageContext";
import { AdminEmptyState } from "./AdminEmptyState";
import { toggleSelectionKey } from "./workspace";

export interface AdminDataSelection<T> {
  selectedRowKeys: React.Key[];
  onChange: (keys: React.Key[]) => void;
  getCheckboxProps?: (record: T) => { disabled?: boolean };
}

export interface AdminMobileListProps<T> {
  dataSource: T[];
  rowKey: keyof T | ((record: T) => React.Key);
  rowSelection?: AdminDataSelection<T>;
  renderMobileCard: (record: T, index: number) => React.ReactNode;
  emptyState?: React.ReactNode;
}

export interface AdminDataSurfaceProps<T extends object> {
  loading: boolean;
  skeletonRows?: number;
  dataSource: T[];
  columns: TableColumnsType<T>;
  rowKey: keyof T | ((record: T) => React.Key);
  rowSelection?: AdminDataSelection<T>;
  renderMobileCard: (record: T, index: number) => React.ReactNode;
  mobileEmpty?: React.ReactNode;
  pagination?: CursorPaginationProps;
  tableLocale?: TableProps<T>["locale"];
}

function resolveRowKey<T>(
  record: T,
  rowKey: keyof T | ((record: T) => React.Key),
  index: number,
): string | number {
  const raw =
    typeof rowKey === "function"
      ? rowKey(record)
      : (record[rowKey] as unknown as React.Key);
  if (typeof raw === "number" || typeof raw === "string") return raw;
  if (raw !== undefined && raw !== null) return String(raw);
  return index;
}

export function AdminMobileList<T>({
  dataSource,
  rowKey,
  rowSelection,
  renderMobileCard,
  emptyState,
}: AdminMobileListProps<T>) {
  const { locale } = useLanguage();
  const isVi = locale === "vi";

  if (dataSource.length === 0) {
    return (
      <div>
        {emptyState ?? (
          <AdminEmptyState
            title={isVi ? "Không có dữ liệu phù hợp" : "No matching results"}
          />
        )}
      </div>
    );
  }

  return (
    <div className="divide-y divide-[var(--border-subtle)]">
      {dataSource.map((record, index) => {
        const key = resolveRowKey(record, rowKey, index);
        const selectedKeys = (rowSelection?.selectedRowKeys ?? []) as Array<
          string | number
        >;
        const isSelected = selectedKeys.includes(key);
        const disabled =
          rowSelection?.getCheckboxProps?.(record)?.disabled ?? false;

        return (
          <div
            key={String(key)}
            className={`flex items-start gap-3 p-3.5 transition-colors ${
              isSelected ? "bg-[var(--primary-light)]" : "bg-[var(--surface-card)]"
            }`}
          >
            {rowSelection && (
              <div className="pt-0.5 shrink-0">
                <Checkbox
                  checked={isSelected}
                  disabled={disabled}
                  aria-label={
                    isVi ? `Chọn mục ${String(key)}` : `Select item ${String(key)}`
                  }
                  onChange={(e) => {
                    const nextKeys = toggleSelectionKey(
                      selectedKeys,
                      key,
                      e.target.checked,
                    );
                    rowSelection.onChange(nextKeys);
                  }}
                />
              </div>
            )}
            <div className="min-w-0 flex-1 wrap-anywhere">{renderMobileCard(record, index)}</div>
          </div>
        );
      })}
    </div>
  );
}

export function AdminDataSurface<T extends object>({
  loading,
  skeletonRows = 6,
  dataSource,
  columns,
  rowKey,
  rowSelection,
  renderMobileCard,
  mobileEmpty,
  pagination,
  tableLocale,
}: AdminDataSurfaceProps<T>) {
  const { locale } = useLanguage();
  const isVi = locale === "vi";

  const fallbackEmpty = mobileEmpty ?? (
    <AdminEmptyState
      title={isVi ? "Không có dữ liệu phù hợp" : "No matching results"}
    />
  );

  const mergedTableLocale: TableProps<T>["locale"] = {
    emptyText: fallbackEmpty,
    ...tableLocale,
  };

  return (
    <div className="admin-data min-w-0 rounded-2xl border border-(--border-subtle) bg-(--surface-card) overflow-hidden shadow-2xs">
      {loading ? (
        <TableSkeleton rows={skeletonRows} />
      ) : (
        <>
          <div className="hidden md:block">
            <Table<T>
              dataSource={dataSource}
              columns={columns}
              rowKey={rowKey}
              size="middle"
              pagination={false}
              scroll={dataSource.length > 0 ? { x: "max-content" } : undefined}
              rowSelection={
                rowSelection && dataSource.length > 0
                  ? {
                      type: "checkbox",
                      selectedRowKeys: rowSelection.selectedRowKeys,
                      onChange: (keys) => rowSelection.onChange(keys),
                      getCheckboxProps: rowSelection.getCheckboxProps,
                    }
                  : undefined
              }
              locale={mergedTableLocale}
            />
          </div>

          <div className="md:hidden">
            <AdminMobileList<T>
              dataSource={dataSource}
              rowKey={rowKey}
              rowSelection={rowSelection}
              renderMobileCard={renderMobileCard}
              emptyState={fallbackEmpty}
            />
          </div>

          {pagination && (dataSource.length > 0 || pagination.hasPrev || pagination.hasNext) && (
            <CursorPagination
              {...pagination}
              isLoading={pagination.isLoading ?? loading}
            />
          )}
        </>
      )}
    </div>
  );
}
