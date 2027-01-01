"use client";

import Link from "next/link";
import { AdminStatusBadge, type AdminStatusTone } from "@/components/admin/ui";
import { DashboardSection, StatCard, StatGrid } from "@/components/admin/dashboard/DashboardPrimitives";
import { ReportChart, ReportPage, SectionLink } from "@/components/admin/dashboard/ReportPage";
import { useLanguage } from "@/contexts/LanguageContext";
import { useReportDays } from "@/hooks/useReportDays";
import { audienceTotals, broadcastsVerdict, comparison, formatNumber } from "@/libs/adminReports";
import { dailyColumns } from "@/libs/dailyReport";
import { useAdminBroadcastDashboard, useAdminNotificationDashboard } from "@/services/dashboardService";
import { ACTION_BITS, hasPermission } from "../../_layout/permissions";
import { useCurrentAdminAccess } from "../../_layout/useAdminAccess";

const STATUSES: Record<string, { tone: AdminStatusTone; vi: string; en: string }> = {
  Pending: { tone: "warning", vi: "Chờ gửi", en: "Waiting" },
  Processing: { tone: "info", vi: "Đang gửi", en: "Sending" },
  Completed: { tone: "success", vi: "Hoàn tất", en: "Completed" },
  Failed: { tone: "danger", vi: "Bị lỗi", en: "Failed" },
};

export default function BroadcastsReportPage() {
  const { locale } = useLanguage();
  const access = useCurrentAdminAccess();
  const [days] = useReportDays();
  const allowed = hasPermission(access, "notifications", ACTION_BITS.read);
  const audienceSource = useAdminNotificationDashboard(allowed, days);
  const broadcastSource = useAdminBroadcastDashboard(allowed, days);
  const audience = audienceSource.data;
  const broadcasts = broadcastSource.data;

  const text = (vi: string, en: string) => (locale === "vi" ? vi : en);
  const number = (value?: number) => formatNumber(value, locale);
  const totals = audience && audienceTotals(audience);
  const points = (audience?.activity ?? []).map(day => ({
    date: day.date,
    joined: (day.newsletterSubscriptions ?? 0) + (day.telegramSubscriptions ?? 0),
    left: (day.newsletterUnsubscriptions ?? 0) + (day.telegramUnsubscriptions ?? 0),
  }));
  const joinedLabel = text("Đăng ký mới", "New subscriptions");
  const leftLabel = text("Ngừng nhận", "Stopped");

  return (
    <ReportPage
      title={text("Báo cáo gửi tin", "Broadcasts report")}
      question={text("Bao nhiêu người nhận tin và gửi có lỗi không?", "How many people receive messages, and does sending work?")}
      sources={[audienceSource, broadcastSource]}
      verdict={audience && broadcasts && broadcastsVerdict(audience, broadcasts, days, locale)}
      csv={{
        filename: "bao-cao-gui-tin",
        columns: dailyColumns(audience?.activity, {
          newsletterSubscriptions: text("Đăng ký email", "Email subscriptions"),
          telegramSubscriptions: text("Đăng ký Telegram", "Telegram subscriptions"),
          newsletterUnsubscriptions: text("Ngừng nhận email", "Email stopped"),
          telegramUnsubscriptions: text("Ngừng nhận Telegram", "Telegram stopped"),
        }),
      }}
    >
      <StatGrid>
        <StatCard label={text("Đang nhận tin", "Receiving messages")} value={number(audience?.activeAudience)}
          note={`${number(audience?.activeNewsletterSubscribers)} email · ${number(audience?.activeTelegramSubscribers)} Telegram`} />
        <StatCard label={joinedLabel} value={number(totals?.joined)} {...comparison(totals?.joined ?? 0, totals?.previousJoined ?? 0, days, locale)} />
        <StatCard label={leftLabel} value={number(totals?.left)} {...comparison(totals?.left ?? 0, totals?.previousLeft ?? 0, days, locale)} />
        <StatCard label={text("Đợt gửi bị lỗi", "Failed broadcasts")} value={number(broadcasts?.failedBroadcasts)}
          alert={(broadcasts?.failedBroadcasts ?? 0) > 0}
          note={broadcasts?.totalBroadcasts
            ? text(`Trong ${number(broadcasts.totalBroadcasts)} đợt gần đây`, `Of ${number(broadcasts.totalBroadcasts)} recent broadcasts`)
            : text("Chưa có đợt gửi nào gần đây", "No recent broadcasts")} />
      </StatGrid>
      <ReportChart title={text("Đăng ký nhận tin mỗi ngày", "Subscriptions per day")} points={points} series={[
        { key: "joined", label: joinedLabel, color: "var(--primary-ink)" },
        { key: "left", label: leftLabel, color: "#d97706" },
      ]} />
      <DashboardSection
        title={text("Các đợt gửi gần đây", "Recent broadcasts")}
        description={text(
          "Hệ thống tự xóa các đợt đã xong (mặc định sau 24 giờ), nên ở đây chỉ có đợt mới. \"Tiếp nhận\" là tin đã vào hàng chờ gửi, chưa chắc đã tới người nhận.",
          "Finished broadcasts are deleted automatically (after 24 hours by default), so only new ones appear here. \"Accepted\" means queued for sending, not yet delivered.",
        )}
        action={<SectionLink href="/admin/broadcasts">{text("Mở lịch sử gửi tin", "Open broadcast history")}</SectionLink>}
      >
        {broadcasts?.recentBroadcasts?.length ? (
          <ul className="m-0 list-none divide-y divide-(--border-subtle) p-0">
            {broadcasts.recentBroadcasts.map(item => {
              const status = STATUSES[item.status] ?? STATUSES.Pending;
              return (
                <li key={item.id} className="flex flex-wrap items-center justify-between gap-x-4 gap-y-2 py-3 first:pt-0 last:pb-0">
                  <div className="min-w-0 flex-1 basis-44">
                    <Link href={`/admin/broadcasts/${item.id}`} className="inline-block py-1 text-sm font-medium wrap-anywhere text-foreground! hover:underline">{item.subject || `#${item.id}`}</Link>
                    <span className="block text-[13px] text-text-secondary">
                      {new Date(item.createdAt).toLocaleString(locale, { dateStyle: "short", timeStyle: "short" })}
                      {" · "}{item.channel === "telegram" ? "Telegram" : item.channel}
                      {" · "}{text(`tiếp nhận ${number(item.succeeded)}/${number(item.recipientCount)}`, `${number(item.succeeded)}/${number(item.recipientCount)} accepted`)}
                    </span>
                  </div>
                  <AdminStatusBadge tone={status.tone} label={status[locale]} />
                </li>
              );
            })}
          </ul>
        ) : (
          <p className="m-0 text-sm text-text-secondary">{text("Không có đợt gửi nào gần đây.", "No recent broadcasts.")}</p>
        )}
      </DashboardSection>
    </ReportPage>
  );
}
