"use client";

import Link from "next/link";
import type { ReactNode } from "react";
import { Button } from "antd";
import {
  CloudServerOutlined,
  CommentOutlined,
  FileTextOutlined,
  FolderOpenOutlined,
  LinkOutlined,
  NotificationOutlined,
  PlusOutlined,
  RightOutlined,
  TeamOutlined,
} from "@ant-design/icons";
import { AdminEmptyState, AdminPageHeader, AdminStatusBadge } from "@/components/admin/ui";
import { DashboardSection, StatCard, StatGrid } from "@/components/admin/dashboard/DashboardPrimitives";
import {
  isWaiting,
  refreshSources,
  ReportActions,
  SectionLink,
  ToneIcon,
  VerdictBadge,
  type ReportSource,
} from "@/components/admin/dashboard/ReportPage";
import { useLanguage } from "@/contexts/LanguageContext";
import { useReportDays } from "@/hooks/useReportDays";
import {
  attentionItems,
  broadcastsVerdict,
  commentsVerdict,
  comparison,
  formatNumber,
  mediaVerdict,
  shortLinksVerdict,
  membersVerdict,
  postsVerdict,
  sumDays,
  systemVerdict,
  type Verdict,
} from "@/libs/adminReports";
import {
  useAdminBroadcastDashboard,
  useAdminContentDashboard,
  useAdminIdentityDashboard,
  useAdminMediaDashboard,
  useAdminShortLinkDashboard,
  useAdminNotificationDashboard,
  useAdminSystemHealth,
  useAdminTransferSummary,
} from "@/services/dashboardService";
import { ACTION_BITS, hasPermission } from "./_layout/permissions";
import { reportSections, type ReportSection } from "./_layout/reports";
import { useCurrentAdminAccess } from "./_layout/useAdminAccess";

const REPORT_ICONS: Record<ReportSection, typeof TeamOutlined> = {
  posts: FileTextOutlined,
  comments: CommentOutlined,
  members: TeamOutlined,
  broadcasts: NotificationOutlined,
  media: FolderOpenOutlined,
  "short-links": LinkOutlined,
  system: CloudServerOutlined,
};

function AttentionRow({ tone, text, children }: Verdict & { children?: ReactNode }) {
  return (
    <li className="grid min-h-11 grid-cols-[auto_minmax(0,1fr)] items-center gap-x-3 py-2 first:pt-0 last:pb-0 sm:grid-cols-[auto_minmax(0,1fr)_auto]">
      <ToneIcon tone={tone} />
      <span className="text-[15px] leading-relaxed font-semibold">{text}</span>
      {children && <span className="max-sm:col-start-2">{children}</span>}
    </li>
  );
}

export default function DashboardPage() {
  const { locale, dict } = useLanguage();
  const access = useCurrentAdminAccess();
  const [days] = useReportDays();
  const sections = reportSections(access, locale);
  const shows = (key: ReportSection) => sections.some(section => section.key === key);

  const content = useAdminContentDashboard(shows("posts") || shows("comments"), days);
  const identity = useAdminIdentityDashboard(shows("members"), days);
  const audience = useAdminNotificationDashboard(shows("broadcasts"), days);
  const broadcasts = useAdminBroadcastDashboard(shows("broadcasts"), days);
  const links = useAdminShortLinkDashboard(shows("short-links"), days);
  const media = useAdminMediaDashboard(shows("media"), days);
  const health = useAdminSystemHealth(shows("system"));
  const transfers = useAdminTransferSummary(shows("system"));

  const text = (vi: string, en: string) => (locale === "vi" ? vi : en);
  const number = (value?: number) => formatNumber(value, locale);

  const reports: Record<ReportSection, { sources: ReportSource[]; verdict: Verdict | undefined }> = {
    posts: { sources: [content], verdict: content.data && postsVerdict(content.data, days, locale) },
    comments: { sources: [content], verdict: content.data && commentsVerdict(content.data, locale) },
    members: { sources: [identity], verdict: identity.data && membersVerdict(identity.data, days, locale) },
    broadcasts: {
      sources: [audience, broadcasts],
      verdict: audience.data && broadcasts.data && broadcastsVerdict(audience.data, broadcasts.data, days, locale),
    },
    "short-links": { sources: [links], verdict: links.data && shortLinksVerdict(links.data, days, locale) },
    media: { sources: [media], verdict: media.data && mediaVerdict(media.data, days, locale) },
    system: { sources: [health, transfers], verdict: systemVerdict(health.data, transfers.data, locale) },
  };
  const rows = sections.map(section => ({ ...section, ...reports[section.key] }));
  const sources = [...new Set(rows.flatMap(row => row.sources))];
  const waiting = sources.some(isWaiting);
  const unchecked = rows.filter(row => row.sources.some(source => source.error)).map(row => row.label);
  const items = attentionItems({
    content: content.data, broadcasts: broadcasts.data, health: health.data, transfers: transfers.data,
  }, locale);

  // Undefined keeps the placeholder, null says that the figure is missing.
  const figure = (source: ReportSource, value: number) => (source.data ? number(value) : source.error ? null : undefined);
  const views = sumDays(content.data?.activity, "viewCount");
  const posts = sumDays(content.data?.activity, "postCount");
  const before = content.data?.previousTotals;

  return (
    <div className="min-w-0 space-y-5 pb-8 text-foreground sm:space-y-6">
      <AdminPageHeader
        title={text("Tổng quan", "Overview")}
        subtitle={text("Hệ thống có ổn không và bạn cần làm gì?", "Is everything fine, and what needs your attention?")}
        actions={
          <ReportActions sources={sources} period={sections.length > 0}>
            {hasPermission(access, "posts", ACTION_BITS.create) && (
              <Link href="/admin/posts/new" className="inline-flex min-h-11 items-center gap-2 rounded-xl bg-primary! px-4 text-sm font-semibold text-white! hover:bg-(--primary-hover)!">
                <PlusOutlined aria-hidden />{dict.adminPosts.newPost}
              </Link>
            )}
          </ReportActions>
        }
      />

      {sections.length === 0 ? (
        <div className="rounded-2xl border border-(--border-subtle) bg-(--surface-card)">
          <AdminEmptyState title={text("Tài khoản của bạn chưa được xem báo cáo nào", "Your account has no reports to show")}
            description={text("Hãy dùng menu để mở phần việc của bạn.", "Use the menu to open the pages you work with.")} />
        </div>
      ) : (
        <>
          <DashboardSection title={text("Việc cần xử lý", "Needs attention")} action={waiting &&
            <span role="status" className="text-[13px] text-text-secondary">{text("Đang kiểm tra…", "Checking…")}</span>
          }>
            <ul aria-live="polite" aria-busy={waiting} className="m-0 list-none divide-y divide-(--border-subtle) p-0">
              {items.map(item => (
                <AttentionRow key={item.key} tone={item.tone} text={item.text}>
                  <SectionLink href={item.href}>{item.action}</SectionLink>
                </AttentionRow>
              ))}
              {waiting ? items.length === 0 && (
                <li className="h-11 rounded-xl bg-(--surface-muted) motion-safe:animate-pulse" />
              ) : unchecked.length > 0 ? (
                <AttentionRow tone="warning" text={text(`Chưa kiểm tra được: ${unchecked.join(", ")}.`, `Could not check: ${unchecked.join(", ")}.`)}>
                  <Button onClick={() => refreshSources(sources)}>{dict.common.retry}</Button>
                </AttentionRow>
              ) : items.length === 0 && (
                <AttentionRow tone="good" text={text("Không có việc nào cần xử lý.", "Nothing needs your attention.")} />
              )}
            </ul>
          </DashboardSection>

          {(shows("posts") || shows("members") || shows("broadcasts")) && <StatGrid>
            {shows("posts") && <>
              <StatCard href="/admin/reports/posts" label={text("Lượt xem", "Views")} value={figure(content, views)}
                {...(content.data && comparison(views, before?.viewCount ?? 0, days, locale))} />
              <StatCard href="/admin/reports/posts" label={text("Bài mới đăng", "New posts")} value={figure(content, posts)}
                {...(content.data && comparison(posts, before?.postCount ?? 0, days, locale))} />
            </>}
            {shows("members") && (
              <StatCard href="/admin/reports/members" label={text("Thành viên mới", "New members")}
                value={figure(identity, identity.data?.newUsersInPeriod ?? 0)}
                {...(identity.data && comparison(identity.data.newUsersInPeriod ?? 0, identity.data.previousNewUsers ?? 0, days, locale))} />
            )}
            {shows("broadcasts") && (
              <StatCard href="/admin/reports/broadcasts" label={text("Đang nhận tin", "Receiving messages")}
                value={figure(audience, audience.data?.activeAudience ?? 0)}
                note={audience.data && `${number(audience.data.activeNewsletterSubscribers)} email · ${number(audience.data.activeTelegramSubscribers)} Telegram`} />
            )}
          </StatGrid>}

          <DashboardSection title={text("Từng phần của hệ thống", "Each part of the system")}>
            <ul className="m-0 list-none divide-y divide-(--border-subtle) p-0">
              {rows.map(row => {
                const Icon = REPORT_ICONS[row.key];
                const loading = !row.verdict && row.sources.some(isWaiting);
                return (
                  <li key={row.key}>
                    <Link href={row.href} className="group grid min-h-16 grid-cols-[auto_minmax(0,1fr)_auto] items-center gap-x-3 gap-y-1 py-3 text-foreground! sm:grid-cols-[auto_130px_minmax(0,1fr)_auto_auto]">
                      <span className="grid size-9 place-items-center rounded-xl bg-(--primary-light) text-base text-primary-ink"><Icon aria-hidden /></span>
                      <strong className="text-sm font-semibold group-hover:underline">{row.label}</strong>
                      <span className="text-sm leading-relaxed text-text-secondary max-sm:order-last max-sm:col-span-2 max-sm:col-start-2">
                        {row.verdict?.text ?? (loading ? dict.common.loading : text("Chưa tải được số liệu.", "The figures could not be loaded."))}
                      </span>
                      {row.verdict ? <VerdictBadge tone={row.verdict.tone} locale={locale} />
                        : loading ? <span />
                        : <AdminStatusBadge tone="neutral" label={text("Chưa rõ", "Unknown")} />}
                      <RightOutlined aria-hidden className="text-xs text-text-secondary max-sm:hidden!" />
                    </Link>
                  </li>
                );
              })}
            </ul>
          </DashboardSection>
        </>
      )}
    </div>
  );
}
