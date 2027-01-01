"use client";

import { DashboardSection, StatCard, StatGrid } from "@/components/admin/dashboard/DashboardPrimitives";
import { RankedList } from "@/components/admin/dashboard/RankedList";
import { ReportChart, ReportPage, SectionLink } from "@/components/admin/dashboard/ReportPage";
import { useLanguage } from "@/contexts/LanguageContext";
import { useReportDays } from "@/hooks/useReportDays";
import { comparison, commentsVerdict, formatNumber, sumDays } from "@/libs/adminReports";
import { dailyColumns } from "@/libs/dailyReport";
import { useAdminContentDashboard } from "@/services/dashboardService";
import { ACTION_BITS, hasPermission } from "../../_layout/permissions";
import { useCurrentAdminAccess } from "../../_layout/useAdminAccess";

export default function CommentsReportPage() {
  const { locale } = useLanguage();
  const access = useCurrentAdminAccess();
  const [days] = useReportDays();
  const source = useAdminContentDashboard(hasPermission(access, "comments", ACTION_BITS.read), days);
  const data = source.data;

  const text = (vi: string, en: string) => (locale === "vi" ? vi : en);
  const number = (value?: number) => formatNumber(value, locale);
  const added = sumDays(data?.activity, "commentCount");
  const addedLabel = text("Bình luận mới", "New comments");

  return (
    <ReportPage
      title={text("Báo cáo bình luận", "Comments report")}
      question={text("Còn bao nhiêu bình luận chờ duyệt, có bị tồn không?", "How many comments are waiting, and for how long?")}
      sources={[source]}
      verdict={data && commentsVerdict(data, locale)}
      csv={{ filename: "bao-cao-binh-luan", columns: dailyColumns(data?.activity, { commentCount: addedLabel }) }}
    >
      <StatGrid>
        <StatCard label={text("Đang chờ duyệt", "Waiting for review")} value={number(data?.pendingComments)} note={text("Độc giả chưa thấy", "Readers cannot see them yet")} />
        <StatCard label={text("Chờ quá 24 giờ", "Waiting over 24 hours")} value={number(data?.pendingOver24Hours)}
          alert={(data?.pendingOver24Hours ?? 0) > 0} note={text("Nên duyệt trước", "Review these first")} />
        <StatCard label={addedLabel} value={number(added)} {...comparison(added, data?.previousTotals?.commentCount ?? 0, days, locale)} />
        <StatCard label={text("Spam hoặc bị từ chối", "Spam or rejected")}
          value={number((data?.spamComments ?? 0) + (data?.rejectedComments ?? 0))} note={text("Từ trước đến nay", "Since the beginning")} />
      </StatGrid>
      <ReportChart title={text("Bình luận mới mỗi ngày", "New comments per day")} points={data?.activity}
        series={[{ key: "commentCount", label: addedLabel, color: "var(--primary-ink)" }]} />
      <DashboardSection
        title={text("Tất cả bình luận theo trạng thái", "All comments by status")}
        action={<SectionLink href="/admin/comments">{text("Mở trang duyệt bình luận", "Open comment review")}</SectionLink>}
      >
        <RankedList
          emptyText={text("Chưa có bình luận", "No comments yet")}
          items={!data?.totalComments ? [] : [
            { id: "approved", label: text("Đã duyệt", "Approved"), amount: data.approvedComments },
            { id: "pending", label: text("Chờ duyệt", "Waiting"), amount: data.pendingComments },
            { id: "spam", label: "Spam", amount: data.spamComments },
            { id: "rejected", label: text("Bị từ chối", "Rejected"), amount: data.rejectedComments },
          ].map(item => ({ ...item, value: number(item.amount) }))}
        />
      </DashboardSection>
    </ReportPage>
  );
}
