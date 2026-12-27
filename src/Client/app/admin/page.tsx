"use client";

import Link from "next/link";
import useSWR from "swr";
import { useMemo, useState, type ReactNode } from "react";
import {
  AppstoreOutlined,
  BarChartOutlined,
  CheckCircleOutlined,
  ClockCircleOutlined,
  CloudServerOutlined,
  CommentOutlined,
  CompassOutlined,
  DatabaseOutlined,
  ExclamationCircleOutlined,
  EyeOutlined,
  FileImageOutlined,
  FileTextOutlined,
  FolderOutlined,
  GlobalOutlined,
  MailOutlined,
  PlusOutlined,
  ReloadOutlined,
  RocketOutlined,
  SafetyCertificateOutlined,
  SendOutlined,
  StarOutlined,
  TagsOutlined,
  TeamOutlined,
  UserSwitchOutlined,
} from "@ant-design/icons";
import { FilterSelect } from "@/components/public/FilterSelect";
import { EditorialStatus } from "@/components/admin/dashboard/EditorialStatus";
import {
  DashboardSection,
  DashboardStatCard,
  MetricBar,
  SourceStatus,
  TrendChart,
  formatBytes,
  formatCompactNumber,
  formatPercent,
} from "@/components/admin/dashboard/DashboardPrimitives";
import { AdminStatusBadge } from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import { DailyReport } from "@/components/common/DailyReport";
import { dailyColumns, periodChange, transferSummary } from "@/libs/dailyReport";
import { getSystemNotifications } from "@/services/systemNotifications";
import {
  useAdminBroadcastDashboard,
  useAdminContentDashboard,
  useAdminIdentityDashboard,
  useAdminMediaDashboard,
  useAdminNotificationDashboard,
} from "@/services/dashboardService";
import { ACTION_BITS, hasPermission } from "./_layout/permissions";
import { taxonomyLabel, taxonomySections } from "./_layout/taxonomy";
import { securityLabel, securitySections } from "./_layout/security";
import { audienceLabel, audiencePaths } from "./_layout/audience";
import { useCurrentAdminAccess } from "./_layout/useAdminAccess";

type Period = 7 | 14 | 30 | 90;
type DashboardView = "all" | "content" | "operations";

function MiniMetric({
  label,
  value,
  hint,
  icon,
}: {
  label: string;
  value: ReactNode;
  hint?: string;
  icon?: ReactNode;
}) {
  return (
    <div className="rounded-lg border border-[var(--border-subtle)] bg-[var(--surface-muted)]/60 p-3.5">
      <div className="flex items-center justify-between gap-2">
        <span className="text-xs font-medium text-[var(--text-secondary)]">
          {label}
        </span>
        {icon && (
          <span className="text-xs text-[var(--text-secondary)]">
            {icon}
          </span>
        )}
      </div>
      <div className="mt-1.5 text-lg font-bold tracking-tight text-[var(--foreground)] tabular-nums">
        {value}
      </div>
      {hint && (
        <div className="mt-0.5 truncate text-[11px] text-[var(--text-secondary)]">
          {hint}
        </div>
      )}
    </div>
  );
}

function RankedList({
  items,
  emptyText,
}: {
  items: Array<{ id: string | number; label: string; value: string; numericValue?: number; hint?: string }>;
  emptyText: string;
}) {
  if (items.length === 0) {
    return (
      <div className="grid min-h-32 place-items-center rounded-lg border border-dashed border-[var(--border-subtle)] bg-[var(--surface-muted)]/50 p-4 text-center text-xs text-[var(--text-secondary)]">
        {emptyText}
      </div>
    );
  }

  const maxValue = Math.max(
    1,
    ...items.map((item) => {
      if (item.numericValue !== undefined) return item.numericValue;
      const parsed = parseFloat(item.value.replace(/[^0-9.]/g, ""));
      return isNaN(parsed) ? 1 : parsed;
    })
  );

  return (
    <div className="space-y-2">
      {items.map((item, index) => {
        const itemVal =
          item.numericValue !== undefined
            ? item.numericValue
            : parseFloat(item.value.replace(/[^0-9.]/g, "")) || 0;
        const widthPercent = Math.min(100, Math.max(6, (itemVal / maxValue) * 100));

        return (
          <div
            key={item.id}
            className="relative flex items-center gap-3 overflow-hidden rounded-lg border border-[var(--border-subtle)] bg-[var(--surface-card)] px-3 py-2.5"
          >
            <div
              className="pointer-events-none absolute inset-y-0 left-0 bg-[var(--surface-muted)]/75 transition-all duration-300"
              style={{ width: `${widthPercent}%` }}
            />

            <span className="relative w-6 shrink-0 font-mono text-xs font-semibold tabular-nums text-[var(--text-secondary)]">
              {String(index + 1).padStart(2, "0")}
            </span>

            <div className="relative min-w-0 flex-1">
              <div className="truncate text-[13px] font-medium text-[var(--foreground)]">
                {item.label}
              </div>
              {item.hint && (
                <div className="mt-0.5 truncate text-[11px] text-[var(--text-secondary)]">
                  {item.hint}
                </div>
              )}
            </div>

            <span className="relative shrink-0 text-xs font-semibold tabular-nums text-[var(--foreground)]">
              {item.value}
            </span>
          </div>
        );
      })}
    </div>
  );
}

function QuickLink({
  href,
  icon,
  label,
  hint,
}: {
  href: string;
  icon: ReactNode;
  label: string;
  hint: string;
}) {
  return (
    <Link
      href={href}
      className="group flex min-h-[56px] items-center gap-3 rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-card)] p-3.5 no-underline transition-colors duration-150 hover:border-[#235c52] dark:hover:border-[#34d399] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
    >
      <span className="grid h-9 w-9 shrink-0 place-items-center rounded-lg border border-[var(--border-subtle)] bg-[var(--surface-muted)] text-[15px] text-[#235c52] transition-colors duration-150 group-hover:border-[#235c52] group-hover:bg-[#235c52] group-hover:text-white dark:text-[#34d399] dark:group-hover:border-[#2a6f63] dark:group-hover:bg-[#2a6f63] dark:group-hover:text-white">
        {icon}
      </span>
      <span className="min-w-0 flex-1">
        <span className="block truncate text-[13px] font-semibold text-[var(--foreground)] transition-colors group-hover:text-[#235c52] dark:group-hover:text-[#34d399]">
          {label}
        </span>
        <span className="mt-0.5 block truncate text-[11px] text-[var(--text-secondary)]">
          {hint}
        </span>
      </span>
    </Link>
  );
}

export default function DashboardPage() {
  const { locale, dict } = useLanguage();
  const access = useCurrentAdminAccess();
  const [period, setPeriod] = useState<Period>(30);
  const [activeView, setActiveView] = useState<DashboardView>("all");

  const text = (vi: string, en: string) => (locale === "vi" ? vi : en);
  const number = (value = 0) => formatCompactNumber(value, locale);

  const canReadPosts = hasPermission(access, "posts", ACTION_BITS.read);
  const canCreatePosts = hasPermission(access, "posts", ACTION_BITS.create);
  const canReadComments = hasPermission(access, "comments", ACTION_BITS.read);
  const canReadCategories = hasPermission(access, "categories", ACTION_BITS.read);
  const canReadTags = hasPermission(access, "tags", ACTION_BITS.read);
  const canReadSeries = hasPermission(access, "series", ACTION_BITS.read);
  const taxonomy = taxonomySections(access, locale);
  const security = securitySections(access, locale);
  const canReadUsers = hasPermission(access, "users", ACTION_BITS.read);
  const canReadRoles = hasPermission(access, "roles", ACTION_BITS.read);
  const canReadMedia = hasPermission(access, "media", ACTION_BITS.read);
  const canReadNotifications = hasPermission(access, "notifications", ACTION_BITS.read);
  const contentEnabled = canReadPosts || canReadComments || canReadCategories || canReadTags || canReadSeries;
  const identityEnabled = canReadUsers || canReadRoles;

  const contentSource = useAdminContentDashboard(contentEnabled, period, 5);
  const identitySource = useAdminIdentityDashboard(identityEnabled, period, 5);
  const mediaSource = useAdminMediaDashboard(canReadMedia, period, 5);
  const notificationSource = useAdminNotificationDashboard(canReadNotifications, period);
  const broadcastSource = useAdminBroadcastDashboard(canReadNotifications, period, 5);
  const showContentSection = activeView === "all" || activeView === "content";
  const showOperationsSection = activeView === "all" || activeView === "operations";
  const transfers = useSWR(
    showOperationsSection && access ? ["transfer-report", access.username, period] : null,
    async () => transferSummary(await getSystemNotifications(50), period),
    { refreshInterval: 60_000, revalidateOnFocus: false, shouldRetryOnError: false },
  );
  const transferCounts = transfers.data;

  const sources = useMemo(
    () => [
      { enabled: contentEnabled, ...contentSource },
      { enabled: identityEnabled, ...identitySource },
      { enabled: canReadMedia, ...mediaSource },
      { enabled: canReadNotifications, ...notificationSource },
      { enabled: canReadNotifications, ...broadcastSource },
    ],
    [
      broadcastSource,
      canReadMedia,
      canReadNotifications,
      contentEnabled,
      contentSource,
      identityEnabled,
      identitySource,
      mediaSource,
      notificationSource,
    ]
  );

  const isRefreshing = transfers.isValidating || sources.some((source) => source.enabled && source.isValidating);
  const enabledSourceCount = sources.filter((source) => source.enabled).length;
  const healthySourceCount = sources.filter(
    (source) => source.enabled && source.data && !source.error
  ).length;
  const sourceErrorCount = sources.filter((source) => source.enabled && source.error).length;

  const refreshAll = () => {
    if (showOperationsSection) void transfers.mutate().catch(() => undefined);
    sources.forEach((source) => {
      if (source.enabled) void source.mutate().catch(() => undefined);
    });
  };

  const content = contentSource.data;
  const identity = identitySource.data;
  const media = mediaSource.data;
  const notifications = notificationSource.data;
  const broadcasts = broadcastSource.data;

  const publicationRate = content?.totalPosts
    ? ((content.publishedPosts ?? 0) / content.totalPosts) * 100
    : 0;
  const moderationBacklog = content?.totalComments
    ? ((content.pendingComments ?? 0) / content.totalComments) * 100
    : 0;
  const userActivationRate = identity?.totalUsers
    ? ((identity.activeUsers ?? 0) / identity.totalUsers) * 100
    : 0;
  const deliveryAttempts =
    (broadcasts?.deliveredRecipients ?? 0) + (broadcasts?.failedRecipients ?? 0);
  const deliveryRate =
    deliveryAttempts > 0
      ? ((broadcasts?.deliveredRecipients ?? 0) / deliveryAttempts) * 100
      : 0;
  const newsletterRetention = notifications?.totalNewsletterSubscribers
    ? ((notifications.activeNewsletterSubscribers ?? 0) / notifications.totalNewsletterSubscribers) * 100
    : 0;
  const telegramRetention = notifications?.totalTelegramSubscribers
    ? ((notifications.activeTelegramSubscribers ?? 0) / notifications.totalTelegramSubscribers) * 100
    : 0;

  const latestGeneratedAt = [
    content?.generatedAt,
    identity?.generatedAt,
    media?.generatedAt,
    notifications?.generatedAt,
    broadcasts?.generatedAt,
  ]
    .filter((value): value is string => Boolean(value))
    .sort()
    .at(-1);

  const activity = content?.activity ?? [];
  const reportColumns = [
    ...dailyColumns(showContentSection ? activity : [], {
      ...(canReadPosts && content?.canReadPosts && {
        postCount: text("Bài xuất bản", "Posts published"),
        viewCount: text("Lượt xem", "Views"),
      }),
      ...(canReadComments && content?.canReadComments && { commentCount: text("Bình luận", "Comments") }),
    }),
    ...dailyColumns(showContentSection && canReadUsers && identity?.canReadUsers ? identity.activity : [], {
      newUsers: text("Thành viên mới", "New members"),
      logins: text("Thành viên đăng nhập lần cuối", "Users by last login"),
    }),
    ...dailyColumns(showContentSection && canReadNotifications ? notifications?.activity : [], {
      newsletterSubscriptions: text("Đăng ký email", "Email subscriptions"),
      newsletterUnsubscriptions: text("Ngừng nhận email", "Email deactivations"),
      telegramSubscriptions: text("Đăng ký Telegram", "Telegram subscriptions"),
      telegramUnsubscriptions: text("Ngừng nhận Telegram", "Telegram deactivations"),
    }),
    ...dailyColumns(showOperationsSection && canReadMedia ? media?.activity : [], {
      fileCount: text("Tệp tải lên", "Uploads"),
      byteCount: text("Dung lượng (byte)", "Size (bytes)"),
    }),
    ...dailyColumns(showOperationsSection && canReadNotifications ? broadcasts?.activity : [], {
      broadcastCount: text("Chiến dịch mới", "New campaigns"),
      recipientCount: text("Lượt nhận dự kiến", "Target recipients"),
    }),
  ];
  const comparison = (key: "postCount" | "viewCount" | "commentCount") => {
    const total = activity.reduce((sum, day) => sum + (day[key] ?? 0), 0);
    const previous = content?.previousTotals;
    return previous && `${periodChange(total, previous[key] ?? 0)} ${text("so với kỳ trước", "vs previous period")}`;
  };

  const views: { key: DashboardView; label: string; Icon: typeof CompassOutlined }[] = [
    { key: "all", label: dict.admin.dashboardViewOverview, Icon: CompassOutlined },
    { key: "content", label: dict.admin.dashboardViewContent, Icon: FileTextOutlined },
    { key: "operations", label: dict.admin.dashboardViewOperations, Icon: CloudServerOutlined },
  ];
  const readyForExport = enabledSourceCount > 0 && healthySourceCount === enabledSourceCount;
  const unavailable = text("Chưa tải được dữ liệu", "Data unavailable");
  const dailyReport = readyForExport && <DailyReport columns={reportColumns} filename={`admin-${activeView}`} />;
  const canSeeActivity = canReadPosts || canReadComments;

  return (
    <main className="min-w-0 space-y-5 pb-8 text-foreground sm:space-y-6" data-testid="admin-dashboard">
      <header className="flex flex-wrap items-center justify-between gap-4 pt-1">
        <div>
          <h1 className="text-[26px] leading-tight font-bold tracking-tight sm:text-[30px]">
            {text("Tổng quan quản trị", "Admin dashboard")}
          </h1>
          <div className="mt-2 flex flex-wrap items-center gap-x-3 gap-y-1 text-[13px] text-text-secondary">
            <a href="#report-sources" className="inline-flex items-center gap-2 font-medium text-text-secondary! hover:underline">
              <span aria-hidden className={`size-2 rounded-full ${sourceErrorCount ? "bg-amber-500" : readyForExport ? "bg-emerald-500" : "bg-slate-400"}`} />
              {healthySourceCount}/{enabledSourceCount} {text("báo cáo sẵn sàng", "reports ready")}
            </a>
            {latestGeneratedAt && <span>
              {text("Cập nhật lúc", "Updated at")} {new Date(latestGeneratedAt).toLocaleTimeString(locale, { hour: "2-digit", minute: "2-digit" })}
            </span>}
          </div>
        </div>
        <div className="flex min-w-0 flex-wrap items-center gap-2.5 max-sm:w-full">
          <div className="min-w-0 max-sm:flex-1" data-testid="dashboard-period">
            <FilterSelect label={text("Khoảng thời gian thống kê", "Statistics period")}
              value={String(period)} onChange={value => setPeriod(Number(value) as Period)}
              className="w-full sm:w-44" options={[7, 14, 30, 90].map(days => ({
                value: String(days), label: text(`${days} ngày gần nhất`, `Last ${days} days`),
              }))} />
          </div>
          <button type="button" onClick={refreshAll} disabled={isRefreshing} data-testid="dashboard-refresh"
            aria-label={dict.admin.refresh} title={dict.admin.refresh}
            className="inline-flex size-11 cursor-pointer items-center justify-center rounded-xl border border-(--border-subtle) bg-(--surface-card) text-base text-text-secondary hover:border-primary/50 hover:text-primary-ink disabled:cursor-wait">
            <ReloadOutlined aria-hidden spin={isRefreshing} />
          </button>
          {canCreatePosts && (
            <Link href="/admin/posts/new" title={dict.adminPosts.newPost} aria-label={dict.adminPosts.newPost}
              className="inline-flex min-h-11 min-w-11 items-center justify-center gap-2 rounded-xl bg-primary! px-3 text-sm font-semibold text-white! transition-colors hover:bg-(--primary-hover)! sm:px-5">
              <PlusOutlined aria-hidden /><span className="hidden sm:inline">{dict.adminPosts.newPost}</span>
            </Link>
          )}
        </div>
      </header>

      <div className="flex flex-wrap items-center justify-between gap-x-4 border-b border-(--border-subtle)">
        <div className="flex items-stretch justify-between gap-2 max-sm:w-full sm:gap-6">
          {views.map(({ key, label, Icon }) => (
            <button type="button" key={key} aria-pressed={activeView === key} onClick={() => setActiveView(key)}
              className="inline-flex min-h-12 cursor-pointer items-center justify-center gap-2 border-b-[3px] border-transparent text-[13px] font-semibold text-text-secondary hover:text-primary-ink aria-pressed:border-primary-ink aria-pressed:text-primary-ink sm:text-sm">
              <Icon aria-hidden className="text-base max-sm:hidden!" />{label}
            </button>
          ))}
        </div>
        <span className="hidden text-[13px] text-text-secondary lg:inline">{text("Theo ngày UTC, gồm hôm nay", "UTC days, including today")}</span>
      </div>

      {sourceErrorCount > 0 && (
        <div role="alert" className="flex flex-wrap items-center justify-between gap-2 rounded-2xl border border-amber-300/50 bg-amber-50 px-4 py-2 text-sm text-amber-900 dark:bg-amber-900/20 dark:text-amber-200">
          <span>{text("Một số báo cáo chưa tải được. Cần đủ dữ liệu để xuất CSV.", "Some reports are unavailable. CSV export requires complete data.")}</span>
          <button type="button" className="min-h-11 cursor-pointer font-semibold underline" disabled={isRefreshing} onClick={refreshAll}>{dict.common.retry}</button>
        </div>
      )}

      {showContentSection && (canSeeActivity || canReadUsers) && (
        <div data-testid="dashboard-kpis" className="grid min-w-0 grid-cols-2 gap-3 sm:gap-4 xl:grid-cols-[repeat(auto-fit,minmax(min(100%,210px),1fr))]">
          {canReadPosts && (
            <DashboardStatCard
              label={text("Tổng bài viết", "Total posts")}
              value={number(content?.totalPosts ?? 0)}
              description={text(
                `${number(content?.publishedPosts ?? 0)} xuất bản · ${number(content?.draftPosts ?? 0)} bản nháp`,
                `${number(content?.publishedPosts ?? 0)} published · ${number(content?.draftPosts ?? 0)} drafts`
              )}
              icon={<FileTextOutlined />}
              tone="teal"
              href="/admin/posts"
              badge={text(`${formatPercent(publicationRate)} công khai`, `${formatPercent(publicationRate)} live`)}
              loading={contentSource.isLoading}
              unavailable={!contentSource.data && contentSource.error ? unavailable : undefined}
            />
          )}
          {canReadPosts && (
            <DashboardStatCard
              label={text("Tổng lượt xem", "Total views")}
              value={(content?.totalViews ?? 0).toLocaleString(locale)}
              description={text(
                `${number(content?.totalSaves ?? 0)} lưu · ${number(content?.featuredPosts ?? 0)} nổi bật`,
                `${number(content?.totalSaves ?? 0)} saves · ${number(content?.featuredPosts ?? 0)} featured`
              )}
              icon={<EyeOutlined />}
              tone="blue"
              href="/admin/posts"
              badge={text(`${(content?.averageReadingMinutes ?? 0).toFixed(1)} phút đọc`, `${(content?.averageReadingMinutes ?? 0).toFixed(1)}m read`)}
              loading={contentSource.isLoading}
              unavailable={!contentSource.data && contentSource.error ? unavailable : undefined}
            />
          )}
          {canReadComments && (
            <DashboardStatCard
              label={text("Chờ duyệt", "Pending review")}
              value={number(content?.pendingComments ?? 0)}
              description={text(
                `${number(content?.totalComments ?? 0)} bình luận · ${number(
                  (content?.spamComments ?? 0) + (content?.rejectedComments ?? 0)
                )} gắn cờ`,
                `${number(content?.totalComments ?? 0)} comments · ${number(
                  (content?.spamComments ?? 0) + (content?.rejectedComments ?? 0)
                )} flagged`
              )}
              icon={<CommentOutlined />}
              tone={(content?.pendingComments ?? 0) > 0 ? "amber" : "teal"}
              href="/admin/comments"
              badge={formatPercent(moderationBacklog)}
              loading={contentSource.isLoading}
              unavailable={!contentSource.data && contentSource.error ? unavailable : undefined}
            />
          )}
          {canReadUsers && (
            <DashboardStatCard
              label={text("Thành viên", "Members")}
              value={number(identity?.totalUsers ?? 0)}
              description={text(
                `+${number(identity?.newUsersInPeriod ?? 0)} thành viên mới`,
                `+${number(identity?.newUsersInPeriod ?? 0)} new in period`
              )}
              icon={<TeamOutlined />}
              tone="blue"
              href="/admin/users"
              badge={text(`${formatPercent(userActivationRate)} hoạt động`, `${formatPercent(userActivationRate)} active`)}
              loading={identitySource.isLoading}
              unavailable={!identitySource.data && identitySource.error ? unavailable : undefined}
            />
          )}
        </div>
      )}

      {showContentSection && canSeeActivity && content && (
        <div className="grid min-w-0 gap-5 xl:grid-cols-[minmax(0,1.65fr)_minmax(360px,1fr)]">
          <DashboardSection
            title={text("Hoạt động nội dung", "Content activity")}
            description={text(`Tổng trong ${period} ngày · Chọn chỉ số để xem theo ngày`, `${period}-day totals · Select a metric to see daily values`)}
          >
            <TrendChart
              points={activity} locale={locale}
              emptyText={text("Chưa có dữ liệu trong kỳ này", "No activity in this period")}
              series={[
                ...(canReadPosts ? [
                  { key: "viewCount", label: text("Lượt xem", "Views"), color: "var(--primary-ink)", hint: comparison("viewCount") },
                  { key: "postCount", label: text("Bài xuất bản", "Published"), color: "#0284c7", hint: comparison("postCount") },
                ] : []),
                ...(canReadComments ? [{ key: "commentCount", label: text("Bình luận", "Comments"), color: "#d97706", hint: comparison("commentCount") }] : []),
              ]}
            />
          </DashboardSection>
          <EditorialStatus data={content} posts={canReadPosts} comments={canReadComments} />
        </div>
      )}

      {showContentSection && dailyReport}

      {showContentSection && canReadPosts && content?.canReadPosts && (
        <DashboardSection
          title={text(`Xếp hạng theo lượt xem trong ${period} ngày`, `Most viewed in the last ${period} days`)}
          description={text("Tính theo ngày xem, kể cả bài đăng từ các kỳ trước.", "By view date, including posts published earlier.")}
        >
          <div className="grid gap-5 md:grid-cols-[repeat(auto-fit,minmax(240px,1fr))]">
            {[
              { title: text("Bài viết", "Posts"), items: content.periodPosts },
              ...(canReadUsers ? [{ title: text("Tác giả", "Authors"), items: content.periodAuthors }] : []),
              ...(canReadCategories ? [{ title: text("Chuyên mục", "Categories"), items: content.periodCategories }] : []),
            ].map((group) => (
              <div key={group.title} className="min-w-0">
                <h3 className="m-0 mb-3 text-xs font-semibold uppercase tracking-wider text-[var(--text-secondary)]">
                  {group.title}
                </h3>
                <RankedList
                  emptyText={text("Chưa có lượt xem trong kỳ", "No views in this period")}
                  items={(group.items ?? []).map((item) => ({
                    id: item.id,
                    label: item.name || `#${item.id}`,
                    value: number(item.viewCount),
                    numericValue: item.viewCount,
                  }))}
                />
              </div>
            ))}
          </div>
        </DashboardSection>
      )}

      {/* SECTION: CONTENT ARCHITECTURE & PERFORMANCE */}
      {showContentSection && content && (canReadPosts || canReadCategories || canReadTags || canReadSeries) && (
        <DashboardSection
          eyebrow={text("Hiệu quả nội dung", "Content insights")}
          title={text("Hiệu suất & cấu trúc nội dung", "Performance and content structure")}
          description={text(
            "Bài viết theo tổng lượt xem và phân loại theo số bài trên toàn hệ thống.",
            "All-time post views and current post counts by taxonomy."
          )}
        >
          <div className="grid gap-5 lg:grid-cols-[repeat(auto-fit,minmax(220px,1fr))]">
            {canReadPosts && (
              <div>
                <h3 className="m-0 mb-3 flex items-center gap-2 text-xs font-semibold uppercase tracking-wider text-[var(--text-secondary)]">
                  <FileTextOutlined className="text-[#235c52] dark:text-[#34d399]" />
                  <span>{text("Bài có hiệu suất cao", "Top-performing posts")}</span>
                </h3>
                <RankedList
                  emptyText={text("Chưa có bài viết", "No posts yet")}
                  items={(content?.topPosts ?? []).map((post) => ({
                    id: post.id,
                    label: post.title,
                    value: number(post.viewCount),
                    numericValue: post.viewCount,
                    hint:
                      text(`${number(post.saveCount ?? 0)} lưu`, `${number(post.saveCount ?? 0)} saves`) +
                      (canReadComments ? ` · ${number(post.commentCount ?? 0)} ${text("bình luận", "comments")}` : ""),
                  }))}
                />
              </div>
            )}
            {canReadCategories && (
              <div>
                <h3 className="m-0 mb-3 flex items-center gap-2 text-xs font-semibold uppercase tracking-wider text-[var(--text-secondary)]">
                  <FolderOutlined className="text-sky-600 dark:text-sky-400" />
                  <span>{text("Chuyên mục dẫn đầu", "Leading categories")}</span>
                </h3>
                <RankedList
                  emptyText={text("Chưa có chuyên mục", "No categories yet")}
                  items={(content?.topCategories ?? []).map((item) => ({
                    id: item.id,
                    label: item.name,
                    value: `${number(item.postCount)} ${text("bài", "posts")}`,
                    numericValue: item.postCount,
                  }))}
                />
              </div>
            )}
            {canReadTags && (
              <div>
                <h3 className="m-0 mb-3 flex items-center gap-2 text-xs font-semibold uppercase tracking-wider text-[var(--text-secondary)]">
                  <TagsOutlined className="text-amber-600 dark:text-amber-400" />
                  <span>{text("Thẻ dùng nhiều", "Most-used tags")}</span>
                </h3>
                <RankedList
                  emptyText={text("Chưa có thẻ", "No tags yet")}
                  items={(content?.topTags ?? []).map((item) => ({
                    id: item.id,
                    label: item.name,
                    value: `${number(item.postCount)} ${text("bài", "posts")}`,
                    numericValue: item.postCount,
                  }))}
                />
              </div>
            )}
            {canReadSeries && (
              <div>
                <h3 className="m-0 mb-3 flex items-center gap-2 text-xs font-semibold uppercase tracking-wider text-[var(--text-secondary)]">
                  <AppstoreOutlined className="text-[#235c52] dark:text-[#34d399]" />
                  <span>{text("Series nổi bật", "Top series")}</span>
                </h3>
                <RankedList
                  emptyText={text("Chưa có series", "No series yet")}
                  items={(content?.topSeries ?? []).map((item) => ({
                    id: item.id,
                    label: item.name,
                    value: `${number(item.postCount)} ${text("bài", "posts")}`,
                    numericValue: item.postCount,
                  }))}
                />
              </div>
            )}
          </div>

          <div className="mt-5 grid grid-cols-2 gap-3 border-t border-[var(--border-subtle)] pt-4 md:grid-cols-3 xl:grid-cols-6">
            {canReadCategories && (
              <MiniMetric
                label={text("Chuyên mục", "Categories")}
                value={number(content?.totalCategories ?? 0)}
                hint={text(
                  `${number(content?.activeCategories ?? 0)} hoạt động`,
                  `${number(content?.activeCategories ?? 0)} active`
                )}
                icon={<FolderOutlined />}
              />
            )}
            {canReadTags && (
              <MiniMetric
                label={text("Thẻ phân loại", "Tags")}
                value={number(content?.totalTags ?? 0)}
                hint={text(
                  `${number(content?.activeTags ?? 0)} hoạt động`,
                  `${number(content?.activeTags ?? 0)} active`
                )}
                icon={<TagsOutlined />}
              />
            )}
            {canReadSeries && (
              <MiniMetric
                label="Series"
                value={number(content?.totalSeries ?? 0)}
                hint={text(
                  `${number(content?.activeSeries ?? 0)} hoạt động`,
                  `${number(content?.activeSeries ?? 0)} active`
                )}
                icon={<AppstoreOutlined />}
              />
            )}
            {canReadPosts && (
              <MiniMetric
                label={text(`Bài mới / ${period} ngày`, `New / ${period}d`)}
                value={number(content?.postsInPeriod ?? 0)}
                hint={text("Theo ngày tạo", "By creation date")}
                icon={<RocketOutlined />}
              />
            )}
            {canReadPosts && (
              <MiniMetric
                label={text("Đọc trung bình", "Avg. read time")}
                value={`${(content?.averageReadingMinutes ?? 0).toFixed(1)}m`}
                hint={text("Trên mọi bài viết", "Across all posts")}
                icon={<BarChartOutlined />}
              />
            )}
            {canReadPosts && (
              <MiniMetric
                label={text("Bài nổi bật", "Featured")}
                value={number(content?.featuredPosts ?? 0)}
                hint={text("Đang hiển thị nổi bật", "Currently featured")}
                icon={<StarOutlined />}
              />
            )}
          </div>
        </DashboardSection>
      )}

      {/* SECTION: AUDIENCE GROWTH & REACH */}
      {showContentSection && ((canReadUsers && identity) || (canReadNotifications && notifications)) && (
        <div className="grid gap-5 xl:grid-cols-[repeat(auto-fit,minmax(440px,1fr))]">
          {canReadUsers && identity && (
            <DashboardSection
              eyebrow={text("Tăng trưởng thành viên", "Audience growth")}
              title={text(`Tăng trưởng thành viên ${period} ngày`, `${period}-day member growth`)}
              description={text(
                "Thành viên mới và số người dùng theo ngày đăng nhập gần nhất.",
                "New registrations and users grouped by their most recent login date."
              )}
            >
              <TrendChart
                points={identity?.activity ?? []}
                locale={locale}
                emptyText={text("Chưa có thành viên mới", "No growth in this period")}
                series={[
                  { key: "newUsers", label: text("Thành viên mới", "New users"), color: "#0284c7" },
                  { key: "logins", label: text("Đăng nhập lần cuối", "Last login"), color: "var(--primary-ink)" },
                ]}
              />
              <div className="mt-4 grid grid-cols-2 gap-3 border-t border-[var(--border-subtle)] pt-3 sm:grid-cols-4">
                <MiniMetric
                  label={text("Đang hoạt động", "Active")}
                  value={number(identity?.activeUsers ?? 0)}
                  hint={formatPercent(userActivationRate)}
                />
                <MiniMetric
                  label={text("Tạm khóa", "Inactive")}
                  value={number(identity?.inactiveUsers ?? 0)}
                />
                <MiniMetric
                  label={text("Đã xác thực", "Confirmed")}
                  value={number(identity?.confirmedUsers ?? 0)}
                />
                <MiniMetric
                  label={text("Mới trong kỳ", "New in period")}
                  value={number(identity?.newUsersInPeriod ?? 0)}
                />
              </div>
            </DashboardSection>
          )}

          {canReadNotifications && notifications && (
            <DashboardSection
              eyebrow={text("Kênh nhận tin", "Audience reach")}
              title={text(`Tăng trưởng tệp nhận tin ${period} ngày`, `${period}-day audience reach`)}
              description={text(
                "Đăng ký và ngừng nhận theo mốc mới nhất còn lưu của mỗi địa chỉ email hoặc tài khoản Telegram.",
                "Subscriptions and deactivations by the latest recorded dates for each email or Telegram account."
              )}
            >
              <TrendChart
                points={notifications?.activity ?? []}
                locale={locale}
                emptyText={text("Chưa có thay đổi trong kỳ", "No changes in this period")}
                series={[
                  { key: "newsletterSubscriptions", label: text("Đăng ký Email", "Email newsletter"), color: "#d97706" },
                  { key: "telegramSubscriptions", label: "Telegram", color: "#0284c7" },
                  { key: "newsletterUnsubscriptions", label: text("Ngừng email", "Email stops"), color: "#e11d48" },
                  { key: "telegramUnsubscriptions", label: text("Ngừng Telegram", "Telegram stops"), color: "#64748b" },
                ]}
              />
              <div className="mt-4 grid grid-cols-2 gap-3 border-t border-[var(--border-subtle)] pt-3 sm:grid-cols-4">
                <MiniMetric
                  label={text("Bản tin Email", "Email Newsletter")}
                  value={number(notifications?.activeNewsletterSubscribers ?? 0)}
                  hint={`${formatPercent(newsletterRetention)} ${text("hoạt động", "active")}`}
                  icon={<MailOutlined />}
                />
                <MiniMetric
                  label="Telegram"
                  value={number(notifications?.activeTelegramSubscribers ?? 0)}
                  hint={`${formatPercent(telegramRetention)} ${text("hoạt động", "active")}`}
                  icon={<SendOutlined />}
                />
                <MiniMetric
                  label={text("Đã liên kết", "Linked")}
                  value={number(notifications?.linkedTelegramSubscribers ?? 0)}
                  icon={<UserSwitchOutlined />}
                />
                <MiniMetric
                  label={text("Lượt đăng ký hoạt động", "Active subscriptions")}
                  value={number(notifications?.activeAudience ?? 0)}
                  icon={<GlobalOutlined />}
                />
              </div>
              {notifications && (
                <div className="mt-3 grid grid-cols-2 gap-3">
                  <MiniMetric
                    label={text("Ngừng email trong kỳ", "Email stops in period")}
                    value={number(notifications.activity?.reduce((sum, day) => sum + (day.newsletterUnsubscriptions ?? 0), 0) ?? 0)}
                  />
                  <MiniMetric
                    label={text("Ngừng Telegram trong kỳ", "Telegram stops in period")}
                    value={number(notifications.activity?.reduce((sum, day) => sum + (day.telegramUnsubscriptions ?? 0), 0) ?? 0)}
                  />
                </div>
              )}
            </DashboardSection>
          )}
        </div>
      )}

      {showOperationsSection && (canReadMedia || canReadNotifications || canReadRoles) && (
        <div className="grid min-w-0 grid-cols-2 gap-3 sm:gap-4 xl:grid-cols-[repeat(auto-fit,minmax(min(100%,210px),1fr))]">
          {canReadNotifications && (
            <DashboardStatCard
              label={text("Người nhận tin", "Reachable audience")}
              value={number(notifications?.activeAudience ?? 0)}
              description={text(
                `${number(notifications?.activeNewsletterSubscribers ?? 0)} Email · ${number(
                  notifications?.activeTelegramSubscribers ?? 0
                )} Telegram`,
                `${number(notifications?.activeNewsletterSubscribers ?? 0)} Email · ${number(
                  notifications?.activeTelegramSubscribers ?? 0
                )} Telegram`
              )}
              icon={<GlobalOutlined />}
              tone="teal"
              href="/admin/newsletter-subscriptions"
              badge={`+${number(
                (notifications?.newsletterSubscribersInPeriod ?? 0) +
                  (notifications?.telegramSubscribersInPeriod ?? 0)
              )}`}
              loading={notificationSource.isLoading}
              unavailable={!notificationSource.data && notificationSource.error ? unavailable : undefined}
            />
          )}
          {canReadNotifications && (
            <DashboardStatCard
              label={text("Tỷ lệ tiếp nhận", "Queue success rate")}
              value={deliveryAttempts ? formatPercent(deliveryRate) : "—"}
              description={text(
                `${number(broadcasts?.deliveredRecipients ?? 0)} đã tiếp nhận · ${number(
                  broadcasts?.failedRecipients ?? 0
                )} thất bại`,
                `${number(broadcasts?.deliveredRecipients ?? 0)} accepted · ${number(
                  broadcasts?.failedRecipients ?? 0
                )} failed`
              )}
              icon={<SendOutlined />}
              tone={
                deliveryRate >= 95 || deliveryAttempts === 0
                  ? "teal"
                  : deliveryRate >= 80
                  ? "amber"
                  : "rose"
              }
              href="/admin/broadcasts"
              badge={text(`${number(broadcasts?.totalBroadcasts ?? 0)} chiến dịch`, `${number(broadcasts?.totalBroadcasts ?? 0)} campaigns`)}
              loading={broadcastSource.isLoading}
              unavailable={!broadcastSource.data && broadcastSource.error ? unavailable : undefined}
            />
          )}
          {canReadMedia && (
            <DashboardStatCard
              label={text("Thư viện media", "Media assets")}
              value={formatBytes(media?.totalBytes ?? 0, locale)}
              description={text(
                `${number(media?.totalFiles ?? 0)} tệp · ${number(media?.imagesMissingAltText ?? 0)} thiếu mô tả ảnh`,
                `${number(media?.totalFiles ?? 0)} files · ${number(media?.imagesMissingAltText ?? 0)} missing alt`
              )}
              icon={<FileImageOutlined />}
              tone={(media?.imagesMissingAltText ?? 0) > 0 ? "amber" : "blue"}
              href="/admin/media"
              badge={`+${number(media?.filesInPeriod ?? 0)}`}
              loading={mediaSource.isLoading}
              unavailable={!mediaSource.data && mediaSource.error ? unavailable : undefined}
            />
          )}
          {canReadRoles && (
            <DashboardStatCard
              label={text("Vai trò", "Roles")}
              value={number(identity?.totalRoles ?? 0)}
              description={text(
                `${number(identity?.activeRoles ?? 0)} hoạt động · ${number(
                  identity?.privilegedRoles ?? 0
                )} toàn quyền`,
                `${number(identity?.activeRoles ?? 0)} active · ${number(
                  identity?.privilegedRoles ?? 0
                )} privileged`
              )}
              icon={<SafetyCertificateOutlined />}
              tone="slate"
              href="/admin/roles"
              badge={text(`${number(identity?.systemRoles ?? 0)} mặc định`, `${number(identity?.systemRoles ?? 0)} built-in`)}
              loading={identitySource.isLoading}
              unavailable={!identitySource.data && identitySource.error ? unavailable : undefined}
            />
          )}
        </div>
      )}

      {!showContentSection && dailyReport}
      {showOperationsSection && (canReadMedia || canReadNotifications || canReadRoles) && (
        <div className="grid gap-5 xl:grid-cols-[repeat(auto-fit,minmax(300px,1fr))]">
          {canReadMedia && media && (
            <DashboardSection
              eyebrow={text("Kho lưu trữ", "Media library")}
              title={text("Thống kê thư viện ảnh & tệp", "Media library")}
              description={text(
                "Dung lượng lưu trữ, phân bổ định dạng tệp và mô tả ảnh hỗ trợ tìm kiếm.",
                "Storage usage, file format mix, and image descriptions."
              )}
            >
              <div className="grid grid-cols-2 gap-3">
                <MiniMetric
                  label={text("Hình ảnh", "Images")}
                  value={number(media?.imageFiles ?? 0)}
                  icon={<FileImageOutlined />}
                />
                <MiniMetric
                  label={text("Tài liệu", "Documents")}
                  value={number(media?.documentFiles ?? 0)}
                  icon={<FileTextOutlined />}
                />
                <MiniMetric
                  label={text("Video", "Video")}
                  value={number(media?.videoFiles ?? 0)}
                  icon={<RocketOutlined />}
                />
                <MiniMetric
                  label={text("Khác", "Other")}
                  value={number(media?.otherFiles ?? 0)}
                  icon={<DatabaseOutlined />}
                />
              </div>
              <div className="mt-4 space-y-2">
                {(media?.topMimeTypes ?? []).map((item) => (
                  <div
                    key={item.mimeType}
                    className="flex items-center justify-between gap-3 rounded-lg border border-[var(--border-subtle)] bg-[var(--surface-muted)]/60 px-3 py-2 text-xs"
                  >
                    <span className="truncate font-medium text-[var(--foreground)]">
                      {({
                        "image/jpeg": "JPG",
                        "image/png": "PNG",
                        "image/webp": "WebP",
                        "image/gif": "GIF",
                        "application/pdf": "PDF",
                      }[item.mimeType] ?? (item.mimeType.split("/")[1]?.toUpperCase() || item.mimeType))}
                    </span>
                    <span className="shrink-0 font-semibold tabular-nums text-[var(--foreground)]">
                      {number(item.fileCount)} · {formatBytes(item.byteCount, locale)}
                    </span>
                  </div>
                ))}
              </div>
              {(media?.imagesMissingAltText ?? 0) > 0 && (
                <Link
                  href="/admin/media"
                  className="mt-4 flex min-h-[44px] items-center justify-between gap-2 rounded-lg border border-amber-200/80 bg-amber-50/90 p-3 text-xs text-amber-900 no-underline transition-colors hover:bg-amber-100/80 dark:border-amber-800/60 dark:bg-amber-950/40 dark:text-amber-200 dark:hover:bg-amber-950/60 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                >
                  <div className="flex min-w-0 items-start gap-2">
                    <ExclamationCircleOutlined className="mt-0.5 shrink-0 text-amber-600 dark:text-amber-400" />
                    <div className="min-w-0">
                      <span className="block font-semibold">
                        {text("Cần bổ sung mô tả ảnh", "Image descriptions needed")}
                      </span>
                      <span className="mt-0.5 block truncate text-[11px] text-amber-700 dark:text-amber-300">
                        {text(
                          `${number(media?.imagesMissingAltText ?? 0)} ảnh chưa có mô tả ngắn (alt)`,
                          `${number(media?.imagesMissingAltText ?? 0)} images are missing descriptions`
                        )}
                      </span>
                    </div>
                  </div>
                  <span className="shrink-0 rounded-md border border-amber-300/80 bg-amber-100 px-2.5 py-1 text-[11px] font-medium text-amber-900 dark:border-amber-700/60 dark:bg-amber-900/60 dark:text-amber-200">
                    {text("Xử lý", "Review")}
                  </span>
                </Link>
              )}
            </DashboardSection>
          )}

          {canReadNotifications && broadcasts && (
            <DashboardSection
              eyebrow={text("Chiến dịch gửi tin", "Campaigns")}
              title={text("Tình trạng các đợt gửi tin", "Campaign delivery overview")}
              description={text(
                "Tổng hợp trạng thái các chiến dịch gửi qua Email và Telegram.",
                "Status overview across all Email and Telegram campaigns."
              )}
            >
              <div className="grid grid-cols-2 gap-3">
                <MiniMetric
                  label={text("Hoàn tất", "Completed")}
                  value={number(broadcasts?.completedBroadcasts ?? 0)}
                  icon={<CheckCircleOutlined className="text-[#235c52] dark:text-[#34d399]" />}
                />
                <MiniMetric
                  label={text("Chờ gửi", "Pending")}
                  value={number(broadcasts?.pendingBroadcasts ?? 0)}
                  icon={<DatabaseOutlined className="text-amber-500" />}
                />
                <MiniMetric
                  label={text("Đang gửi", "Processing")}
                  value={number(broadcasts?.processingBroadcasts ?? 0)}
                  icon={<ClockCircleOutlined className="text-sky-500" />}
                />
                <MiniMetric
                  label={text("Thất bại", "Failed")}
                  value={number(broadcasts?.failedBroadcasts ?? 0)}
                  icon={<SafetyCertificateOutlined className="text-rose-500" />}
                />
              </div>
              <div className="mt-4 space-y-3">
                <MetricBar
                  label={text("Hệ thống đã tiếp nhận", "Queued")}
                  value={broadcasts?.deliveredRecipients ?? 0}
                  total={deliveryAttempts}
                  color="bg-[#235c52] dark:bg-[#34d399]"
                />
                <MetricBar
                  label={text("Chưa gửi được", "Failed")}
                  value={broadcasts?.failedRecipients ?? 0}
                  total={deliveryAttempts}
                  color="bg-rose-500"
                />
              </div>
              <div className="mt-4 flex flex-wrap gap-2">
                {(broadcasts?.channels ?? []).map((channel) => (
                  <span
                    key={channel.channel}
                    className="inline-flex items-center gap-1.5 rounded-md border border-[var(--border-subtle)] bg-[var(--surface-muted)] px-2.5 py-1 text-[11px] font-medium text-[var(--foreground)]"
                  >
                    <span className="h-1.5 w-1.5 rounded-full bg-[#235c52] dark:bg-[#34d399]" />
                    <span className="uppercase">{channel.channel}</span>
                    <span className="tabular-nums text-[var(--text-secondary)]">
                      ({number(channel.recipientCount)})
                    </span>
                  </span>
                ))}
              </div>
            </DashboardSection>
          )}

          {canReadRoles && identity && (
            <DashboardSection
              eyebrow={text("Phân quyền", "Access roles")}
              title={text("Phân bổ vai trò & quyền", "Role distribution")}
              description={text(
                "Các vai trò đang có nhiều thành viên nhất và nhóm quyền quản trị.",
                "Most-assigned roles and administrative access overview."
              )}
            >
              <RankedList
                emptyText={text("Chưa có dữ liệu vai trò", "No role data")}
                items={(identity?.topRoles ?? []).map((role) => ({
                  id: role.id,
                  label: role.name,
                  value: `${number(role.userCount)} ${text("người dùng", "users")}`,
                  numericValue: role.userCount,
                  hint: role.code,
                }))}
              />
              <div className="mt-4 grid grid-cols-3 gap-2 border-t border-[var(--border-subtle)] pt-3">
                <MiniMetric
                  label={text("Hoạt động", "Active")}
                  value={number(identity?.activeRoles ?? 0)}
                />
                <MiniMetric
                  label={text("Mặc định", "Built-in")}
                  value={number(identity?.systemRoles ?? 0)}
                />
                <MiniMetric
                  label={text("Toàn quyền", "Full access")}
                  value={number(identity?.privilegedRoles ?? 0)}
                />
              </div>
            </DashboardSection>
          )}
        </div>
      )}

      {showOperationsSection && canReadNotifications && broadcasts && (
        <DashboardSection
          title={text(`Kết quả theo kênh trong ${period} ngày`, `Channel results over ${period} days`)}
          description={text(
            "Theo ngày tạo chiến dịch. Tỷ lệ tính trên các lượt đã xử lý. Hệ thống tiếp nhận tin vào hàng đợi trước khi gửi đến người nhận.",
            "By campaign creation date. Rates cover processed recipients. Messages enter the queue before delivery."
          )}
        >
          {broadcasts.periodChannels?.length ? (
            <div className="overflow-x-auto">
              <table className="w-full text-right text-xs whitespace-nowrap tabular-nums">
                <thead>
                  <tr className="border-b border-[var(--border-subtle)] bg-[var(--surface-muted)]">
                    {[
                      text("Kênh", "Channel"),
                      text("Chiến dịch", "Campaigns"),
                      text("Người nhận", "Target recipients"),
                      text("Đã tiếp nhận", "Accepted"),
                      text("Lỗi", "Failed"),
                      text("Chờ xử lý", "Remaining"),
                      text("Tỷ lệ thành công", "Success rate"),
                    ].map((label) => (
                      <th
                        key={label}
                        scope="col"
                        className="p-3 font-semibold text-[var(--text-secondary)] first:text-left"
                      >
                        {label}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  {broadcasts.periodChannels.map((channel) => {
                    const queued = channel.succeeded ?? 0;
                    const failed = channel.failed ?? 0;
                    const processed = queued + failed;
                    const targets = channel.recipientCount ?? 0;
                    return (
                      <tr key={channel.channel} className="border-t border-[var(--border-subtle)]">
                        <th scope="row" className="p-3 text-left font-semibold uppercase text-[var(--foreground)]">
                          {channel.channel}
                        </th>
                        <td className="p-3 text-[var(--foreground)]">{number(channel.broadcastCount)}</td>
                        <td className="p-3 text-[var(--foreground)]">{number(targets)}</td>
                        <td className="p-3 text-[var(--foreground)]">{number(queued)}</td>
                        <td className="p-3 text-[var(--foreground)]">{number(failed)}</td>
                        <td className="p-3 text-[var(--foreground)]">{number(Math.max(0, targets - processed))}</td>
                        <td className="p-3 font-semibold text-[var(--foreground)]">
                          {processed ? formatPercent((queued / processed) * 100) : "—"}
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          ) : (
            <p className="m-0 text-xs text-[var(--text-secondary)]">
              {text("Chưa tạo chiến dịch trong kỳ", "No campaigns created in this period")}
            </p>
          )}
        </DashboardSection>
      )}

      {/* SECTION: RECENT BROADCASTS */}
      {showOperationsSection && canReadNotifications && (broadcasts?.recentBroadcasts?.length ?? 0) > 0 && (
        <DashboardSection
          eyebrow={text("Hoạt động gần đây", "Recent campaigns")}
          title={text("Chiến dịch gửi tin gần đây", "Recent campaigns")}
          description={text(
            "5 đợt gửi tin mới nhất và số tin hệ thống đã tiếp nhận để gửi.",
            "The five most recent campaigns and their queued message counts."
          )}
          action={
            <Link
              href="/admin/broadcasts"
              className="inline-flex min-h-[36px] items-center gap-1.5 rounded-lg border border-[var(--border-subtle)] bg-[var(--surface-card)] px-3 py-1.5 text-xs font-medium text-[#235c52] no-underline transition-colors hover:border-[#235c52] hover:bg-[var(--surface-muted)] dark:text-[#34d399] dark:hover:border-[#34d399] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
            >
              {text("Xem tất cả", "View all campaigns")}
            </Link>
          }
        >
          <div className="overflow-x-auto">
            <div className="min-w-[680px] space-y-2">
              {(broadcasts?.recentBroadcasts ?? []).map((item) => {
                const statusTone =
                  item.status === "Completed"
                    ? "success"
                    : item.status === "Failed"
                    ? "danger"
                    : item.status === "Processing"
                    ? "info"
                    : "warning";
                const statusLabel =
                  item.status === "Completed"
                    ? text("Hoàn tất", "Completed")
                    : item.status === "Failed"
                    ? text("Thất bại", "Failed")
                    : item.status === "Processing"
                    ? text("Đang gửi", "Sending")
                    : text("Chờ gửi", "Pending");

                return (
                  <Link
                    key={item.id}
                    href={`/admin/broadcasts/${item.id}`}
                    className="grid grid-cols-[minmax(0,1.2fr)_120px_120px_110px] items-center gap-4 rounded-lg border border-[var(--border-subtle)] bg-[var(--surface-card)] px-4 py-3 no-underline transition-colors duration-150 hover:border-[#235c52] dark:hover:border-[#34d399] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                  >
                    <div className="min-w-0">
                      <div className="truncate text-[13px] font-medium text-[var(--foreground)]">
                        {item.subject}
                      </div>
                      <div className="mt-1 flex items-center gap-2 text-[11px] uppercase tracking-wider text-[var(--text-secondary)]">
                        <span className="rounded-md bg-[var(--surface-muted)] px-1.5 py-0.5 font-mono text-[10px] text-[var(--foreground)]">
                          {item.channel}
                        </span>
                        <span className="tabular-nums">#{item.id}</span>
                      </div>
                    </div>
                    <div className="text-right sm:text-left">
                      <span className="text-xs font-semibold tabular-nums text-[var(--foreground)]">
                        {number(item.recipientCount)}
                      </span>
                      <span className="block text-[11px] text-[var(--text-secondary)]">
                        {text("người nhận", "recipients")}
                      </span>
                    </div>
                    <div className="text-right sm:text-left">
                      <span className="text-xs font-semibold tabular-nums text-[#235c52] dark:text-[#34d399]">
                        {number(item.succeeded)}
                      </span>
                      <span className="block text-[11px] text-[var(--text-secondary)]">
                        {text("đã tiếp nhận", "accepted")}
                      </span>
                    </div>
                    <div className="text-right">
                      <AdminStatusBadge tone={statusTone} label={statusLabel} />
                    </div>
                  </Link>
                );
              })}
            </div>
          </div>
        </DashboardSection>
      )}

      {showOperationsSection && access && (
        <DashboardSection
          title={text(`Nhập và xuất dữ liệu của tôi trong ${period} ngày`, `My imports and exports over ${period} days`)}
          description={text(
            "Lọc theo ngày tạo trong tối đa 50 tác vụ gần nhất bạn có quyền xem. Mở thông báo để tải kết quả hoặc xem lỗi.",
            "By creation date among your 50 most recent accessible jobs. Open notifications for downloads and errors."
          )}
        >
          {transfers.error ? (
            <button
              type="button"
              className="inline-flex min-h-[36px] cursor-pointer items-center rounded-md px-2 text-xs font-medium text-[#235c52] underline dark:text-[#34d399] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
              onClick={() => void transfers.mutate()}
            >
              {text("Chưa tải được lịch sử. Thử lại", "History unavailable. Retry")}
            </button>
          ) : !transferCounts ? (
            <span role="status" className="text-xs text-[var(--text-secondary)]">
              {text("Đang tải…", "Loading…")}
            </span>
          ) : (
            <div className="grid gap-4 md:grid-cols-2">
              {(["import", "export"] as const).map((kind) => {
                const counts = transferCounts[kind];
                return (
                  <div
                    key={kind}
                    className="rounded-lg border border-[var(--border-subtle)] bg-[var(--surface-muted)]/60 p-4"
                  >
                    <h3 className="m-0 mb-3 text-[13px] font-semibold text-[var(--foreground)]">
                      {kind === "import" ? text("Nhập dữ liệu", "Imports") : text("Xuất dữ liệu", "Exports")}
                    </h3>
                    <dl className="m-0 grid grid-cols-2 gap-3 text-xs">
                      {[
                        [text("Chờ hoặc đang chạy", "Pending or running"), counts.pending + counts.processing],
                        [text("Thành công", "Successful"), counts.success],
                        [text("Thất bại", "Failed"), counts.error],
                        ...(kind === "import" ? [[text("Hoàn tất có dòng lỗi", "Completed with row errors"), counts.warning]] : []),
                      ].map(([label, value]) => (
                        <div key={String(label)} className="flex justify-between gap-2">
                          <dt className="text-[var(--text-secondary)]">{label}</dt>
                          <dd className="m-0 font-semibold tabular-nums text-[var(--foreground)]">{value}</dd>
                        </div>
                      ))}
                    </dl>
                  </div>
                );
              })}
            </div>
          )}
        </DashboardSection>
      )}

      {/* SECTION: SYSTEM STATUS & ACTION CENTER */}
      <div id="report-sources" className="grid scroll-mt-24 gap-5 xl:grid-cols-[minmax(0,0.85fr)_minmax(0,1.15fr)]">
        <DashboardSection
          eyebrow={text("Trạng thái dữ liệu", "Report availability")}
          title={text("Tình trạng số liệu báo cáo", "Report data availability")}
          description={text(
            "Trạng thái tải số liệu tổng hợp cho từng nhóm báo cáo trong trang.",
            "Availability of summary reporting data for each dashboard section."
          )}
          className="h-full"
        >
          <div className="space-y-2.5" data-testid="dashboard-source-health">
            <SourceStatus
              label={text("Thống kê bài viết & tương tác", "Articles & engagement stats")}
              enabled={contentEnabled}
              loading={contentSource.isLoading}
              error={contentSource.error}
              healthyText={text("Sẵn sàng", "Ready")}
              loadingText={text("Đang tải", "Loading")}
              unavailableText={text("Không tải được", "Unavailable")}
              restrictedText={text("Chưa có quyền xem", "Restricted")}
            />
            <SourceStatus
              label={text("Thống kê thành viên & vai trò", "Members & roles stats")}
              enabled={identityEnabled}
              loading={identitySource.isLoading}
              error={identitySource.error}
              healthyText={text("Sẵn sàng", "Ready")}
              loadingText={text("Đang tải", "Loading")}
              unavailableText={text("Không tải được", "Unavailable")}
              restrictedText={text("Chưa có quyền xem", "Restricted")}
            />
            <SourceStatus
              label={text("Thống kê thư viện media", "Media library stats")}
              enabled={canReadMedia}
              loading={mediaSource.isLoading}
              error={mediaSource.error}
              healthyText={text("Sẵn sàng", "Ready")}
              loadingText={text("Đang tải", "Loading")}
              unavailableText={text("Không tải được", "Unavailable")}
              restrictedText={text("Chưa có quyền xem", "Restricted")}
            />
            <SourceStatus
              label={text("Thống kê người đăng ký tin", "Subscribers stats")}
              enabled={canReadNotifications}
              loading={notificationSource.isLoading}
              error={notificationSource.error}
              healthyText={text("Sẵn sàng", "Ready")}
              loadingText={text("Đang tải", "Loading")}
              unavailableText={text("Không tải được", "Unavailable")}
              restrictedText={text("Chưa có quyền xem", "Restricted")}
            />
            <SourceStatus
              label={text("Thống kê chiến dịch gửi tin", "Campaign stats")}
              enabled={canReadNotifications}
              loading={broadcastSource.isLoading}
              error={broadcastSource.error}
              healthyText={text("Sẵn sàng", "Ready")}
              loadingText={text("Đang tải", "Loading")}
              unavailableText={text("Không tải được", "Unavailable")}
              restrictedText={text("Chưa có quyền xem", "Restricted")}
            />
          </div>
        </DashboardSection>

        <DashboardSection
          eyebrow={text("Lối tắt nhanh", "Quick actions")}
          title={text("Truy cập nhanh tính năng", "Quick access")}
          description={text(
            "Đi nhanh đến các khu vực quản lý phù hợp với quyền của bạn.",
            "Jump directly to management pages available for your role."
          )}
          className="h-full"
        >
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
            {canCreatePosts && (
              <QuickLink
                href="/admin/posts/new"
                icon={<PlusOutlined />}
                label={dict.adminPosts.newPost}
                hint={text("Mở trình soạn thảo", "Open full-page editor")}
              />
            )}
            {canReadPosts && (
              <QuickLink
                href="/admin/posts"
                icon={<FileTextOutlined />}
                label={text("Bài viết", "Posts")}
                hint={text("Biên tập & xuất bản", "Editorial workflow")}
              />
            )}
            {canReadComments && (
              <QuickLink
                href="/admin/comments"
                icon={<CommentOutlined />}
                label={text("Bình luận", "Comments")}
                hint={text("Kiểm duyệt & thảo luận", "Moderation")}
              />
            )}
            {taxonomy.length > 0 && (
              <QuickLink
                href={taxonomy[0].href}
                icon={<FolderOutlined />}
                label={taxonomyLabel(locale)}
                hint={taxonomy.map((item) => item.label).join(" · ")}
              />
            )}
            {canReadMedia && (
              <QuickLink
                href="/admin/media"
                icon={<FileImageOutlined />}
                label={text("Thư viện media", "Media")}
                hint={text("Ảnh & tệp tải lên", "Images & files")}
              />
            )}
            {security.length > 0 && (
              <QuickLink
                href={security[0].href}
                icon={<SafetyCertificateOutlined />}
                label={securityLabel(locale)}
                hint={security.map(item => item.label).join(" · ")}
              />
            )}
            {canReadNotifications && (
              <QuickLink
                href={audiencePaths.newsletter}
                icon={<SendOutlined />}
                label={audienceLabel(locale)}
                hint={text("Email · Telegram · Lịch sử gửi tin", "Email · Telegram · Broadcast history")}
              />
            )}
          </div>
        </DashboardSection>
      </div>
    </main>
  );
}
