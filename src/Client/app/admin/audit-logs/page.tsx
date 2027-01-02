"use client";

import type { Dayjs } from "dayjs";
import { useState } from "react";
import { Alert, Button, DatePicker, Drawer, InputNumber, Select, type TableColumnsType } from "antd";
import { AuditOutlined, ReloadOutlined } from "@ant-design/icons";
import { AdminDataSurface, AdminEmptyState, AdminPageHeader } from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import { getApiErrorMessage } from "@/libs/api/base";
import { auditActionLabel, auditDetails, useAuditLogs, type AuditLog } from "@/services/auditLogService";
import { SecurityNav } from "../_layout/SecurityNav";
import { useCurrentAdminAccess } from "../_layout/useAdminAccess";

const PAGE_SIZE = 50;
const MODULES: Record<string, [vi: string, en: string]> = {
  posts: ["Bài viết", "Posts"],
  comments: ["Bình luận", "Comments"],
  categories: ["Chuyên mục", "Categories"],
  tags: ["Thẻ từ khóa", "Tags"],
  series: ["Chuỗi bài", "Series"],
  media: ["Media", "Media"],
  short_links: ["Link rút gọn", "Short links"],
  users: ["Người dùng", "Users"],
  roles: ["Vai trò", "Roles"],
  settings: ["Cài đặt", "Settings"],
  notifications: ["Người nhận tin", "Subscribers"],
  broadcasts: ["Chiến dịch gửi tin", "Broadcasts"],
  exports: ["Xuất dữ liệu", "Exports"],
  account: ["Tài khoản cá nhân", "Own account"],
};

export default function AuditLogsPage() {
  const { locale, dict } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const access = useCurrentAdminAccess();
  const [module, setModule] = useState<string>();
  const [actorId, setActorId] = useState<number | null>(null);
  const [range, setRange] = useState<[Dayjs | null, Dayjs | null] | null>(null);
  const [pages, setPages] = useState<number[]>([]);
  const [opened, setOpened] = useState<AuditLog>();
  const query = useAuditLogs({
    module, actorId: actorId ?? undefined, limit: PAGE_SIZE, beforeId: pages.at(-1),
    from: range?.[0]?.startOf("day").toISOString(), to: range?.[1]?.endOf("day").toISOString(),
  });
  const logs = query.data?.logs ?? [];
  const filtered = !!module || !!actorId || !!range;
  const first = () => setPages([]);

  const moduleName = (key: string) => MODULES[key]?.[locale === "en" ? 1 : 0] ?? key;
  const actor = (log: AuditLog) => log.actorName || log.actorUsername || (log.actorId ? `#${log.actorId}` : t("Hệ thống", "System"));
  const date = (log: AuditLog) => new Date(log.createdAt).toLocaleString(locale, { dateStyle: "medium", timeStyle: "medium" });
  const target = (log: AuditLog) => `${moduleName(log.module)}${log.entityId ? ` #${log.entityId}` : ""}`;
  const details = (log: AuditLog) => (
    <Button onClick={() => setOpened(log)} aria-label={t(`Chi tiết ${auditActionLabel(log.action, locale)}`, `Details of ${auditActionLabel(log.action, locale)}`)}>{t("Chi tiết", "Details")}</Button>
  );
  const columns: TableColumnsType<AuditLog> = [
    { title: t("Thời gian", "Time"), key: "time", width: 210, render: (_, log) => <time dateTime={log.createdAt} className="tabular-nums">{date(log)}</time> },
    { title: t("Người thực hiện", "Person"), key: "actor", render: (_, log) => <span className="font-medium wrap-anywhere">{actor(log)}</span> },
    { title: t("Thao tác", "Action"), key: "action", render: (_, log) => auditActionLabel(log.action, locale) },
    { title: t("Đối tượng", "Target"), key: "target", render: (_, log) => target(log) },
    { title: t("Chi tiết", "Details"), key: "details", width: 120, align: "right", render: (_, log) => details(log) },
  ];
  const empty = (
    <AdminEmptyState icon={<AuditOutlined />} title={filtered ? dict.admin.noResults : t("Chưa có thao tác nào", "Nothing was recorded yet")}
      description={filtered ? undefined : t("Các thay đổi trong trang quản trị sẽ được ghi lại ở đây.", "Changes made in the admin area are recorded here.")}
      action={filtered ? <Button onClick={() => { setModule(undefined); setActorId(null); setRange(null); first(); }}>{dict.admin.resetFilters}</Button> : undefined} />
  );

  return (
    <div className="w-full min-w-0 space-y-4">
      <AdminPageHeader title={t("Nhật ký thao tác", "Audit log")}
        subtitle={t("Ai đã thay đổi gì trong trang quản trị, và vào lúc nào.", "Who changed what in the admin area, and when.")}
        actions={<Button icon={<ReloadOutlined />} aria-label={dict.admin.refresh} loading={query.isValidating} onClick={() => void query.mutate()}>{dict.admin.refresh}</Button>} />
      <SecurityNav access={access} activeKey="audit-logs">
        <div className="flex flex-wrap gap-2.5 p-4">
          <Select allowClear className="w-full sm:w-52" value={module} onChange={value => { setModule(value); first(); }}
            aria-label={t("Khu vực", "Area")} placeholder={t("Mọi khu vực", "All areas")}
            options={Object.keys(MODULES).map(value => ({ value, label: moduleName(value) }))} />
          <InputNumber className="w-full! sm:w-44!" min={1} precision={0} controls={false} value={actorId} onChange={value => { setActorId(value); first(); }}
            aria-label={t("ID người thực hiện", "ID of the person")} placeholder={t("ID người thực hiện", "ID of the person")} />
          <DatePicker.RangePicker className="w-full sm:w-72" value={range} onChange={value => { setRange(value); first(); }} format="DD/MM/YYYY"
            placeholder={[t("Từ ngày", "From"), t("Đến ngày", "To")]} />
        </div>
      </SecurityNav>
      {query.error && <Alert type="error" showIcon title={dict.common.cannotLoadData} description={getApiErrorMessage(query.error)}
        action={<Button size="small" onClick={() => void query.mutate()}>{dict.common.retry}</Button>} />}
      {(!query.error || query.data) && (
        <AdminDataSurface<AuditLog> loading={query.isLoading} dataSource={logs} columns={columns} rowKey="id"
          mobileEmpty={empty} tableLocale={{ emptyText: empty }}
          pagination={{
            hasPrev: pages.length > 0, hasNext: !!query.data?.hasMore && logs.length > 0,
            onPrev: () => setPages(list => list.slice(0, -1)), onNext: () => setPages(list => [...list, logs[logs.length - 1].id]),
            count: logs.length, currentPage: pages.length + 1, itemName: t("thao tác", "entries"), isLoading: query.isValidating,
          }}
          renderMobileCard={log => (
            <div className="space-y-2">
              <div className="flex items-start justify-between gap-3">
                <div className="min-w-0"><strong className="block">{auditActionLabel(log.action, locale)}</strong><span className="text-[13px] wrap-anywhere text-text-secondary">{actor(log)} · {target(log)}</span></div>
                {details(log)}
              </div>
              <time dateTime={log.createdAt} className="block text-[13px] text-text-secondary">{date(log)}</time>
            </div>
          )} />
      )}
      <Drawer open={!!opened} onClose={() => setOpened(undefined)} size="min(560px, 100vw)" title={opened && auditActionLabel(opened.action, locale)}>
        {opened && (
          <dl className="m-0 space-y-4 wrap-anywhere">
            {[
              [t("Thời gian", "Time"), date(opened)],
              [t("Người thực hiện", "Person"), `${actor(opened)}${opened.actorUsername ? ` (@${opened.actorUsername})` : ""}${opened.actorId ? ` · ID ${opened.actorId}` : ""}`],
              [t("Đối tượng", "Target"), target(opened)],
              [t("Địa chỉ IP", "IP address"), opened.ipAddress || "—"],
              [t("Trình duyệt", "Browser"), opened.userAgent || "—"],
            ].map(([label, value]) => <div key={label}><dt className="text-[13px] text-text-secondary">{label}</dt><dd className="m-0 mt-0.5 font-medium">{value}</dd></div>)}
            {opened.details && (
              <div>
                <dt className="text-[13px] text-text-secondary">{t("Dữ liệu đã gửi (đã bỏ mật khẩu và tệp)", "Data that was sent (without passwords and files)")}</dt>
                <dd className="m-0 mt-1.5"><pre tabIndex={0} className="m-0 max-h-[50vh] overflow-auto rounded-xl bg-(--surface-muted) p-4 text-[13px] whitespace-pre-wrap">{auditDetails(opened.details)}</pre></dd>
              </div>
            )}
          </dl>
        )}
      </Drawer>
    </div>
  );
}
