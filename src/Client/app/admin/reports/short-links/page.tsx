"use client";

import { DashboardSection, StatCard, StatGrid } from "@/components/admin/dashboard/DashboardPrimitives";
import { RankedList } from "@/components/admin/dashboard/RankedList";
import { ReportChart, ReportPage, SectionLink } from "@/components/admin/dashboard/ReportPage";
import { useLanguage } from "@/contexts/LanguageContext";
import { useSiteSettings } from "@/services/settingsService";
import { useReportDays } from "@/hooks/useReportDays";
import { comparison, formatNumber, shortLinksVerdict } from "@/libs/adminReports";
import { dailyColumns } from "@/libs/dailyReport";
import { useAdminShortLinkDashboard, type ShortLinkReportRow } from "@/services/dashboardService";
import { ACTION_BITS, hasPermission } from "../../_layout/permissions";
import { useCurrentAdminAccess } from "../../_layout/useAdminAccess";

export default function ShortLinksReportPage() {
  const { locale, dict } = useLanguage();
  const access = useCurrentAdminAccess();
  const [days] = useReportDays();
  const source = useAdminShortLinkDashboard(hasPermission(access, "short_links", ACTION_BITS.read), days);
  const data = source.data;

  const text = (vi: string, en: string) => (locale === "vi" ? vi : en);
  const number = (value?: number) => formatNumber(value, locale);
  const created = text("Link mới", "New links");
  const opens = text("Lượt mở", "Opens");
  const t = dict.adminShortLinks;
  const { siteName } = useSiteSettings();
  const labels: Record<string, string> = {
    url: text("Địa chỉ web", "Web address"), post: text("Bài viết", "Post"), author: text("Tác giả", "Author"),
    site: siteName, x: "X", linkedin: "LinkedIn", google: "Google", facebook: "Facebook", zalo: "Zalo",
    telegram: "Telegram", youtube: "YouTube", tiktok: "TikTok", instagram: "Instagram",
  };
  function ranking(rows: ShortLinkReportRow[] = [], kind: "link" | "source" | "device" | "target" | "campaign") {
    return <RankedList emptyText={t.noOpens} items={rows.map(row => ({
      id: kind + "-" + (row.key ?? ""),
      label: kind === "campaign" ? row.label || text("Không gắn chiến dịch", "No campaign")
        : labels[row.key] ?? (t as Record<string, string>)[kind + "_" + row.key] ?? row.label,
      amount: row.value, value: number(row.value),
      href: kind === "link" ? "/admin/short-links/" + row.key : undefined,
    }))} />;
  }

  return (
    <ReportPage
      title={text("Báo cáo link rút gọn", "Short link report")}
      question={text("Link nào được mở nhiều nhất và người đọc đến từ đâu?", "Which links get the most opens and where do readers come from?")}
      sources={[source]}
      verdict={data && shortLinksVerdict(data, days, locale)}
      csv={{ filename: "short-links", columns: dailyColumns(data?.activity, { created, opens }) }}
    >
      <StatGrid>
        <StatCard label={opens} value={number(data?.opensInPeriod)}
          {...comparison(data?.opensInPeriod ?? 0, data?.previousTotals?.opens ?? 0, days, locale)} />
        <StatCard label={created} value={number(data?.createdInPeriod)}
          {...comparison(data?.createdInPeriod ?? 0, data?.previousTotals?.created ?? 0, days, locale)} />
        <StatCard label={text("Tổng số link", "All links")} value={number(data?.totalLinks)}
          note={number(data?.sharedLinks) + text(" từ nút chia sẻ", " from share buttons") + " · " + number(data?.protectedLinks) + text(" có mật khẩu", " password protected")} />
        <StatCard label={text("Đang hoạt động", "Active")} value={number(data?.activeLinks)}
          note={number(data?.disabledLinks) + text(" đã tắt", " disabled") + " · " + number(data?.expiredLinks) + text(" hết hạn", " expired")} />
      </StatGrid>
      <ReportChart title={text("Hoạt động theo ngày", "Daily activity")} points={data?.activity}
        series={[{ key: "opens", label: opens, color: "var(--primary-ink)" }, { key: "created", label: created, color: "#d97706" }]} />
      <DashboardSection title={text("Link được mở nhiều nhất", "Most opened links")}
        action={<SectionLink href="/admin/short-links">{text("Quản lý link", "Manage links")}</SectionLink>}>
        {ranking(data?.topLinks, "link")}
      </DashboardSection>
      <div className="grid gap-5 lg:grid-cols-2">
        <DashboardSection title={text("Lượt mở theo nguồn", "Opens by source")}>{ranking(data?.sources, "source")}</DashboardSection>
        <DashboardSection title={text("Lượt mở theo thiết bị", "Opens by device")}>{ranking(data?.devices, "device")}</DashboardSection>
        <DashboardSection title={text("Lượt mở theo loại đích", "Opens by destination type")}>{ranking(data?.targetTypes, "target")}</DashboardSection>
        <DashboardSection title={text("Lượt mở theo chiến dịch UTM", "Opens by UTM campaign")}>{ranking(data?.campaigns, "campaign")}</DashboardSection>
      </div>
      <p className="text-sm text-text-secondary">{text(
        "Tính lượt mở theo giờ Việt Nam, bỏ qua link đã xóa. Chiến dịch và loại đích lấy theo cài đặt hiện tại của link.",
        "Opens use Vietnam time and exclude deleted links. Campaigns and destinations reflect current link settings.",
      )}</p>
    </ReportPage>
  );
}
