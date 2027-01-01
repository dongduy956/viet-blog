"use client";

import { useState } from "react";
import { Segmented } from "antd";
import { DashboardSection, StatCard, StatGrid } from "@/components/admin/dashboard/DashboardPrimitives";
import { RankedList } from "@/components/admin/dashboard/RankedList";
import { ReportChart, ReportPage } from "@/components/admin/dashboard/ReportPage";
import { useLanguage } from "@/contexts/LanguageContext";
import { useReportDays } from "@/hooks/useReportDays";
import { comparison, formatNumber, postsVerdict, sumDays } from "@/libs/adminReports";
import { dailyColumns } from "@/libs/dailyReport";
import { useAdminContentDashboard } from "@/services/dashboardService";
import { ACTION_BITS, hasPermission } from "../../_layout/permissions";
import { useCurrentAdminAccess } from "../../_layout/useAdminAccess";

type Ranking = "posts" | "authors" | "categories";

export default function PostsReportPage() {
  const { locale } = useLanguage();
  const access = useCurrentAdminAccess();
  const [days] = useReportDays();
  const [selected, setSelected] = useState<Ranking>("posts");
  const source = useAdminContentDashboard(hasPermission(access, "posts", ACTION_BITS.read), days);
  const data = source.data;

  const text = (vi: string, en: string) => (locale === "vi" ? vi : en);
  const number = (value?: number) => formatNumber(value, locale);
  const views = sumDays(data?.activity, "viewCount");
  const posts = sumDays(data?.activity, "postCount");
  const viewsLabel = text("Lượt xem", "Views");
  const postsLabel = text("Bài mới đăng", "New posts");
  const rankings = [
    { value: "posts" as const, label: text("Bài viết", "Posts"), items: data?.periodPosts },
    ...(hasPermission(access, "users", ACTION_BITS.read)
      ? [{ value: "authors" as const, label: text("Tác giả", "Authors"), items: data?.periodAuthors }] : []),
    ...(hasPermission(access, "categories", ACTION_BITS.read)
      ? [{ value: "categories" as const, label: text("Chuyên mục", "Categories"), items: data?.periodCategories }] : []),
  ];
  const ranking = rankings.find(item => item.value === selected) ?? rankings[0];

  return (
    <ReportPage
      title={text("Báo cáo bài viết", "Posts report")}
      question={text("Đăng bao nhiêu bài và bài nào được xem nhiều?", "How much was published, and what do people read?")}
      sources={[source]}
      verdict={data && postsVerdict(data, days, locale)}
      csv={{ filename: "bao-cao-bai-viet", columns: dailyColumns(data?.activity, { viewCount: viewsLabel, postCount: postsLabel }) }}
    >
      <StatGrid>
        <StatCard label={viewsLabel} value={number(views)} {...comparison(views, data?.previousTotals?.viewCount ?? 0, days, locale)} />
        <StatCard label={postsLabel} value={number(posts)} {...comparison(posts, data?.previousTotals?.postCount ?? 0, days, locale)} />
        <StatCard label={text("Bài đang hiển thị", "Published posts")} value={number(data?.publishedPosts)} note={text("Độc giả xem được lúc này", "Readers can see them now")} />
        <StatCard label={text("Bản nháp", "Drafts")} value={number(data?.draftPosts)} note={text("Chưa đăng", "Not published yet")} />
      </StatGrid>
      <ReportChart title={text("Lượt xem và bài mới mỗi ngày", "Views and new posts per day")} points={data?.activity} series={[
        { key: "viewCount", label: viewsLabel, color: "var(--primary-ink)" },
        { key: "postCount", label: postsLabel, color: "#0284c7" },
      ]} />
      <DashboardSection
        title={text("Được xem nhiều nhất", "Most viewed")}
        description={text(`Theo lượt xem trong ${days} ngày qua.`, `By views in the last ${days} days.`)}
        action={rankings.length > 1 && (
          <Segmented<Ranking> value={ranking.value} onChange={setSelected}
            options={rankings.map(({ value, label }) => ({ value, label }))} />
        )}
      >
        <RankedList
          emptyText={text("Chưa có lượt xem trong thời gian này", "No views in this period")}
          items={(ranking.items ?? []).map(item => ({
            id: item.id,
            label: item.name || `#${item.id}`,
            amount: item.viewCount,
            value: text(`${number(item.viewCount)} lượt`, `${number(item.viewCount)} views`),
            href: ranking.value === "posts" ? `/admin/posts/${item.id}` : undefined,
          }))}
        />
      </DashboardSection>
    </ReportPage>
  );
}
