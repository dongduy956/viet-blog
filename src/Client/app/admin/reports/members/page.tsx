"use client";

import { DashboardSection, StatCard, StatGrid } from "@/components/admin/dashboard/DashboardPrimitives";
import { RankedList } from "@/components/admin/dashboard/RankedList";
import { ReportChart, ReportPage, SectionLink } from "@/components/admin/dashboard/ReportPage";
import { useLanguage } from "@/contexts/LanguageContext";
import { useReportDays } from "@/hooks/useReportDays";
import { comparison, formatNumber, membersVerdict } from "@/libs/adminReports";
import { dailyColumns } from "@/libs/dailyReport";
import { useAdminIdentityDashboard } from "@/services/dashboardService";
import { ACTION_BITS, hasPermission } from "../../_layout/permissions";
import { useCurrentAdminAccess } from "../../_layout/useAdminAccess";

export default function MembersReportPage() {
  const { locale } = useLanguage();
  const access = useCurrentAdminAccess();
  const [days] = useReportDays();
  const source = useAdminIdentityDashboard(hasPermission(access, "users", ACTION_BITS.read), days);
  const data = source.data;

  const text = (vi: string, en: string) => (locale === "vi" ? vi : en);
  const number = (value?: number) => formatNumber(value, locale);
  const addedLabel = text("Thành viên mới", "New members");

  return (
    <ReportPage
      title={text("Báo cáo thành viên", "Members report")}
      question={text("Có thêm người mới không và ai đang giữ vai trò gì?", "Are people joining, and who has which role?")}
      sources={[source]}
      verdict={data && membersVerdict(data, days, locale)}
      csv={{ filename: "bao-cao-thanh-vien", columns: dailyColumns(data?.activity, { newUsers: addedLabel }) }}
    >
      <StatGrid>
        <StatCard label={addedLabel} value={number(data?.newUsersInPeriod)}
          {...comparison(data?.newUsersInPeriod ?? 0, data?.previousNewUsers ?? 0, days, locale)} />
        <StatCard label={text("Tất cả thành viên", "All members")} value={number(data?.totalUsers)} note={text("Tính đến hôm nay", "As of today")} />
        <StatCard label={text("Đang hoạt động", "Active")} value={number(data?.activeUsers)} note={text("Đăng nhập được", "Can sign in")} />
        <StatCard label={text("Đang bị khóa", "Locked")} value={number(data?.inactiveUsers)} note={text("Không đăng nhập được", "Cannot sign in")} />
      </StatGrid>
      <ReportChart title={text("Thành viên mới mỗi ngày", "New members per day")} points={data?.activity}
        series={[{ key: "newUsers", label: addedLabel, color: "var(--primary-ink)" }]} />
      {data?.canReadRoles && (
        <DashboardSection
          title={text("Vai trò có nhiều người nhất", "Roles with the most people")}
          action={<SectionLink href="/admin/users">{text("Mở danh sách người dùng", "Open the user list")}</SectionLink>}
        >
          <RankedList
            emptyText={text("Chưa có vai trò nào", "No roles yet")}
            items={(data.topRoles ?? []).map(role => ({
              id: role.id,
              label: role.name,
              amount: role.userCount,
              value: text(`${number(role.userCount)} người`, `${number(role.userCount)} people`),
            }))}
          />
        </DashboardSection>
      )}
    </ReportPage>
  );
}
