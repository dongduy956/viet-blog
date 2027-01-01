"use client";

import { DashboardSection, StatCard, StatGrid } from "@/components/admin/dashboard/DashboardPrimitives";
import { RankedList } from "@/components/admin/dashboard/RankedList";
import { ReportChart, ReportPage, SectionLink } from "@/components/admin/dashboard/ReportPage";
import { useLanguage } from "@/contexts/LanguageContext";
import { useReportDays } from "@/hooks/useReportDays";
import { comparison, fileTypeName, formatBytes, formatNumber, mediaVerdict } from "@/libs/adminReports";
import { dailyColumns } from "@/libs/dailyReport";
import { useAdminMediaDashboard } from "@/services/dashboardService";
import { ACTION_BITS, hasPermission } from "../../_layout/permissions";
import { useCurrentAdminAccess } from "../../_layout/useAdminAccess";

export default function MediaReportPage() {
  const { locale } = useLanguage();
  const access = useCurrentAdminAccess();
  const [days] = useReportDays();
  const source = useAdminMediaDashboard(hasPermission(access, "media", ACTION_BITS.read), days);
  const data = source.data;

  const text = (vi: string, en: string) => (locale === "vi" ? vi : en);
  const number = (value?: number) => formatNumber(value, locale);
  const addedLabel = text("Tệp mới tải lên", "New uploads");

  return (
    <ReportPage
      title={text("Báo cáo thư viện tệp", "File library report")}
      question={text("Tệp đang tốn bao nhiêu dung lượng?", "How much space do the files use?")}
      sources={[source]}
      verdict={data && mediaVerdict(data, days, locale)}
      csv={{
        filename: "bao-cao-thu-vien-tep",
        columns: dailyColumns(data?.activity, { fileCount: addedLabel, byteCount: text("Dung lượng (byte)", "Size (bytes)") }),
      }}
    >
      <StatGrid>
        <StatCard label={text("Dung lượng đang dùng", "Space used")} value={formatBytes(data?.totalBytes, locale)}
          note={text(`Thêm ${formatBytes(data?.bytesInPeriod, locale)} trong ${days} ngày qua`, `${formatBytes(data?.bytesInPeriod, locale)} added in the last ${days} days`)} />
        <StatCard label={text("Số tệp", "Files")} value={number(data?.totalFiles)}
          note={text(`Trong đó có ${number(data?.imageFiles)} ảnh`, `Including ${number(data?.imageFiles)} images`)} />
        <StatCard label={addedLabel} value={number(data?.filesInPeriod)}
          {...comparison(data?.filesInPeriod ?? 0, data?.previousTotals?.fileCount ?? 0, days, locale)} />
        <StatCard label={text("Ảnh thiếu mô tả", "Images without a description")} value={number(data?.imagesMissingAltText)}
          note={text("Nên thêm để dễ tìm kiếm", "Add one so people can find them")} />
      </StatGrid>
      <ReportChart title={text("Tệp tải lên mỗi ngày", "Uploads per day")} points={data?.activity}
        series={[{ key: "fileCount", label: addedLabel, color: "var(--primary-ink)" }]} />
      <DashboardSection
        title={text("Các loại tệp có nhiều nhất", "Most common file types")}
        action={<SectionLink href="/admin/media">{text("Mở thư viện", "Open the library")}</SectionLink>}
      >
        <RankedList
          emptyText={text("Chưa có tệp nào", "No files yet")}
          items={(data?.topMimeTypes ?? []).map(type => ({
            id: type.mimeType,
            label: fileTypeName(type.mimeType, locale),
            amount: type.fileCount,
            value: text(`${number(type.fileCount)} tệp · ${formatBytes(type.byteCount, locale)}`, `${number(type.fileCount)} files · ${formatBytes(type.byteCount, locale)}`),
          }))}
        />
      </DashboardSection>
    </ReportPage>
  );
}
