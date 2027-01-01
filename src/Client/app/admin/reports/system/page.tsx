"use client";

import { AdminStatusBadge, type AdminStatusTone } from "@/components/admin/ui";
import { DashboardSection, StatCard, StatGrid } from "@/components/admin/dashboard/DashboardPrimitives";
import { ReportPage } from "@/components/admin/dashboard/ReportPage";
import { useLanguage } from "@/contexts/LanguageContext";
import { formatNumber, serviceName, systemVerdict } from "@/libs/adminReports";
import { useAdminSystemHealth, useAdminTransferSummary } from "@/services/dashboardService";
import { resourceLabel } from "@/services/systemNotifications";
import { ACTION_BITS, hasPermission } from "../../_layout/permissions";
import { useCurrentAdminAccess } from "../../_layout/useAdminAccess";

const STATUSES: Record<string, { tone: AdminStatusTone; vi: string; en: string }> = {
  healthy: { tone: "success", vi: "Đang chạy", en: "Running" },
  unhealthy: { tone: "danger", vi: "Báo lỗi", en: "Reports a problem" },
  unreachable: { tone: "danger", vi: "Không phản hồi", en: "No answer" },
};

export default function SystemReportPage() {
  const { locale } = useLanguage();
  const access = useCurrentAdminAccess();
  const allowed = hasPermission(access, "settings", ACTION_BITS.read);
  const healthSource = useAdminSystemHealth(allowed);
  const transferSource = useAdminTransferSummary(allowed);
  const services = healthSource.data?.services ?? [];
  const transfers = transferSource.data;

  const text = (vi: string, en: string) => (locale === "vi" ? vi : en);
  const number = (value?: number) => formatNumber(value, locale);
  // A missing summary must not look like "0 errors".
  const transferNumber = (value?: number) => (transfers ? number(value) : null);
  const unavailable = <p className="m-0 text-sm text-text-secondary">{text("Chưa tải được phần này.", "This part could not be loaded.")}</p>;

  return (
    <ReportPage
      title={text("Báo cáo hệ thống", "System report")}
      question={text("Dịch vụ nào đang lỗi và tác vụ nào bị hỏng?", "Is a service down, and did any job fail?")}
      sources={[healthSource, transferSource]}
      verdict={systemVerdict(healthSource.data, transfers, locale)}
      period={false}
      partial
    >
      <StatGrid>
        <StatCard label={text("Dịch vụ đang chạy", "Services running")}
          value={healthSource.data ? `${services.filter(service => service.status === "healthy").length}/${services.length}` : null}
          alert={services.some(service => service.status !== "healthy")} note={text("Kiểm tra lại mỗi phút", "Checked every minute")} />
        <StatCard label={text("Nhập/xuất đang làm", "Imports and exports in progress")}
          value={transferNumber((transfers?.waiting ?? 0) + (transfers?.running ?? 0))}
          note={text(`${number(transfers?.running)} đang chạy, ${number(transfers?.waiting)} đang chờ`, `${number(transfers?.running)} running, ${number(transfers?.waiting)} waiting`)} />
        <StatCard label={text("Nhập/xuất đã xong", "Imports and exports finished")} value={transferNumber(transfers?.completed)}
          note={text(`${number(transfers?.withRowErrors)} lần nhập có dòng bị từ chối`, `${number(transfers?.withRowErrors)} imports had refused rows`)} />
        <StatCard label={text("Nhập/xuất bị lỗi", "Imports and exports failed")} value={transferNumber(transfers?.failed)}
          alert={(transfers?.failed ?? 0) > 0} note={text("Người tạo cần làm lại", "The person has to run them again")} />
      </StatGrid>
      <DashboardSection
        title={text("Các dịch vụ", "Services")}
        description={text(
          "\"Đang chạy\" nghĩa là dịch vụ có trả lời. Trang này không kiểm tra riêng cơ sở dữ liệu hay hàng đợi của từng dịch vụ.",
          "\"Running\" means the service answers. Databases and queues are not checked separately here.",
        )}
      >
        {services.length ? (
          <ul className="m-0 grid list-none gap-x-8 p-0 sm:grid-cols-2">
            {services.map(service => {
              const status = STATUSES[service.status] ?? STATUSES.unreachable;
              return (
                <li key={service.service} className="flex min-h-12 items-center justify-between gap-3 border-b border-(--border-subtle) text-sm">
                  <span className="font-medium">{serviceName(service.service, locale)}</span>
                  <AdminStatusBadge tone={status.tone} label={status[locale]} />
                </li>
              );
            })}
          </ul>
        ) : unavailable}
      </DashboardSection>
      <DashboardSection
        title={text("Nhập/xuất bị lỗi gần đây", "Recent failed imports and exports")}
        description={transfers?.retentionHours ? text(
          `Gồm tác vụ của mọi người. Tác vụ đã xong hoặc lỗi được tự xóa sau ${number(transfers.retentionHours)} giờ.`,
          `Includes everyone's jobs. Finished and failed jobs are deleted after ${number(transfers.retentionHours)} hours.`,
        ) : text("Gồm tác vụ của mọi người.", "Includes everyone's jobs.")}
      >
        {!transfers ? unavailable : transfers.problems?.length ? (
          <ul className="m-0 list-none divide-y divide-(--border-subtle) p-0">
            {transfers.problems.map(problem => (
              <li key={problem.id} className="py-3 text-sm first:pt-0 last:pb-0">
                <div className="flex flex-wrap justify-between gap-x-4">
                  <span className="font-medium">
                    {problem.jobType === "Import" ? text("Nhập", "Import") : text("Xuất", "Export")} {resourceLabel(problem.resourceType ?? "", locale)}
                  </span>
                  <time dateTime={problem.createdAt} className="text-[13px] text-text-secondary">
                    {new Date(problem.createdAt).toLocaleString(locale, { dateStyle: "short", timeStyle: "short" })}
                  </time>
                </div>
                {problem.error && <p className="m-0 mt-1 text-[13px] wrap-anywhere text-text-secondary">{problem.error}</p>}
              </li>
            ))}
          </ul>
        ) : (
          <p className="m-0 text-sm text-text-secondary">{text("Không có lỗi nào.", "No failures.")}</p>
        )}
      </DashboardSection>
    </ReportPage>
  );
}
