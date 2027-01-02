import { usePrivateApi } from "@/libs/api";

export interface DashboardActivityDay {
  date: string;
  postCount: number;
  viewCount: number;
  commentCount: number;
}

export interface DashboardPostSummary {
  id: number;
  title: string;
  slug: string;
  status: string;
  viewCount: number;
  saveCount: number;
  commentCount: number;
  publishedAt: string;
}

export interface DashboardTaxonomySummary {
  id: number;
  name: string;
  postCount: number;
}

export interface DashboardViewRanking {
  id: number;
  name: string;
  viewCount: number;
}

export interface AdminContentDashboard {
  generatedAt: string;
  days: number;
  canReadPosts: boolean;
  canReadComments: boolean;
  canReadCategories: boolean;
  canReadTags: boolean;
  canReadSeries: boolean;
  totalPosts: number;
  publishedPosts: number;
  draftPosts: number;
  archivedPosts: number;
  featuredPosts: number;
  postsInPeriod: number;
  averageReadingMinutes: number;
  totalViews: number;
  totalSaves: number;
  totalComments: number;
  pendingComments: number;
  approvedComments: number;
  spamComments: number;
  rejectedComments: number;
  totalCategories: number;
  activeCategories: number;
  totalTags: number;
  activeTags: number;
  totalSeries: number;
  activeSeries: number;
  activity: DashboardActivityDay[];
  topPosts: DashboardPostSummary[];
  topCategories: DashboardTaxonomySummary[];
  topTags: DashboardTaxonomySummary[];
  topSeries: DashboardTaxonomySummary[];
  previousTotals?: DashboardActivityDay;
  periodPosts?: DashboardViewRanking[];
  periodAuthors?: DashboardViewRanking[];
  periodCategories?: DashboardViewRanking[];
  pendingOver24Hours?: number;
}

export interface IdentityActivityDay {
  date: string;
  newUsers: number;
  logins: number;
}

export interface RoleUsageSummary {
  id: number;
  name: string;
  code: string;
  userCount: number;
}

export interface AdminIdentityDashboard {
  generatedAt: string;
  days: number;
  canReadUsers: boolean;
  canReadRoles: boolean;
  totalUsers: number;
  activeUsers: number;
  inactiveUsers: number;
  confirmedUsers: number;
  newUsersInPeriod: number;
  previousNewUsers?: number;
  loggedInUsersInPeriod: number;
  totalRoles: number;
  activeRoles: number;
  systemRoles: number;
  privilegedRoles: number;
  activity: IdentityActivityDay[];
  topRoles: RoleUsageSummary[];
}

export interface ShortLinkReportRow {
  key: string;
  label: string;
  value: number;
}

interface ShortLinkActivityDay {
  date: string;
  created: number;
  opens: number;
}

export interface AdminShortLinkDashboard {
  totalLinks: number;
  activeLinks: number;
  disabledLinks: number;
  expiredLinks: number;
  sharedLinks: number;
  protectedLinks: number;
  createdInPeriod: number;
  opensInPeriod: number;
  previousTotals?: ShortLinkActivityDay;
  activity: ShortLinkActivityDay[];
  topLinks: ShortLinkReportRow[];
  sources: ShortLinkReportRow[];
  devices: ShortLinkReportRow[];
  campaigns: ShortLinkReportRow[];
  targetTypes: ShortLinkReportRow[];
}

export interface MediaActivityDay {
  date: string;
  fileCount: number;
  byteCount: number;
}

export interface MimeTypeSummary {
  mimeType: string;
  fileCount: number;
  byteCount: number;
}

export interface AdminMediaDashboard {
  generatedAt: string;
  days: number;
  totalFiles: number;
  totalBytes: number;
  imageFiles: number;
  documentFiles: number;
  videoFiles: number;
  otherFiles: number;
  filesInPeriod: number;
  bytesInPeriod: number;
  imagesMissingAltText: number;
  activity: MediaActivityDay[];
  previousTotals?: MediaActivityDay;
  topMimeTypes: MimeTypeSummary[];
}

export interface NotificationActivityDay {
  date: string;
  newsletterSubscriptions: number;
  telegramSubscriptions: number;
  newsletterUnsubscriptions?: number;
  telegramUnsubscriptions?: number;
}

export interface AdminNotificationDashboard {
  generatedAt: string;
  days: number;
  totalNewsletterSubscribers: number;
  activeNewsletterSubscribers: number;
  newsletterSubscribersInPeriod: number;
  totalTelegramSubscribers: number;
  activeTelegramSubscribers: number;
  linkedTelegramSubscribers: number;
  telegramSubscribersInPeriod: number;
  activeAudience: number;
  activity: NotificationActivityDay[];
  previousTotals?: NotificationActivityDay;
}

export interface BroadcastActivityDay {
  date: string;
  broadcastCount: number;
  recipientCount: number;
}

export interface BroadcastChannelSummary {
  channel: string;
  broadcastCount: number;
  recipientCount: number;
  succeeded?: number;
  failed?: number;
}

export interface DashboardBroadcastSummary {
  id: string;
  channel: string;
  subject: string;
  status: string;
  recipientCount: number;
  succeeded: number;
  failed: number;
  createdAt: string;
  scheduledAt: string;
}

export interface AdminBroadcastDashboard {
  generatedAt: string;
  days: number;
  totalBroadcasts: number;
  pendingBroadcasts: number;
  processingBroadcasts: number;
  completedBroadcasts: number;
  failedBroadcasts: number;
  scheduledBroadcasts: number;
  broadcastsInPeriod: number;
  totalRecipients: number;
  deliveredRecipients: number;
  failedRecipients: number;
  activity: BroadcastActivityDay[];
  channels: BroadcastChannelSummary[];
  periodChannels?: BroadcastChannelSummary[];
  recentBroadcasts: DashboardBroadcastSummary[];
}

export interface SystemHealth {
  checkedAt: string;
  services?: { service: string; status: "healthy" | "unhealthy" | "unreachable"; milliseconds?: number }[];
}

export interface TransferProblem {
  id: string;
  jobType: "Import" | "Export";
  resourceType?: string;
  error?: string;
  createdAt: string;
}

/** Imports and exports of every person. Finished ones disappear after `retentionHours`. */
export interface TransferSummary {
  waiting?: number;
  running?: number;
  completed?: number;
  failed?: number;
  withRowErrors?: number;
  retentionHours?: number;
  problems?: TransferProblem[];
}

function dashboardKey(path: string, days: number, limitName: string, limit: number) {
  const query = new URLSearchParams({
    days: String(days),
    [limitName]: String(limit),
  });
  return `${path}?${query.toString()}`;
}

const dashboardConfig = {
  refreshInterval: 60_000,
  revalidateOnFocus: false,
  shouldRetryOnError: false,
} as const;

export function useAdminContentDashboard(enabled: boolean, days = 30, topLimit = 10) {
  return usePrivateApi<AdminContentDashboard>(
    enabled
      ? dashboardKey("/api/admin/dashboard/content", days, "topLimit", topLimit)
      : null,
    dashboardConfig,
  );
}

export function useAdminIdentityDashboard(enabled: boolean, days = 30, topLimit = 10) {
  return usePrivateApi<AdminIdentityDashboard>(
    enabled
      ? dashboardKey("/api/admin/dashboard/identity", days, "topLimit", topLimit)
      : null,
    dashboardConfig,
  );
}

export function useAdminShortLinkDashboard(enabled: boolean, days = 30, topLimit = 10) {
  return usePrivateApi<AdminShortLinkDashboard>(
    enabled ? dashboardKey("/api/admin/dashboard/short-links", days, "topLimit", topLimit) : null,
    dashboardConfig,
  );
}

export function useAdminMediaDashboard(enabled: boolean, days = 30, topLimit = 10) {
  return usePrivateApi<AdminMediaDashboard>(
    enabled
      ? dashboardKey("/api/admin/dashboard/media", days, "topLimit", topLimit)
      : null,
    dashboardConfig,
  );
}

export function useAdminNotificationDashboard(enabled: boolean, days = 30) {
  const query = new URLSearchParams({ days: String(days) });
  return usePrivateApi<AdminNotificationDashboard>(
    enabled ? `/api/admin/dashboard/notifications?${query.toString()}` : null,
    dashboardConfig,
  );
}

export function useAdminBroadcastDashboard(enabled: boolean, days = 30, recentLimit = 10) {
  return usePrivateApi<AdminBroadcastDashboard>(
    enabled
      ? dashboardKey(
          "/api/admin/dashboard/broadcasts",
          days,
          "recentLimit",
          recentLimit,
        )
      : null,
    dashboardConfig,
  );
}

export function useAdminSystemHealth(enabled: boolean) {
  return usePrivateApi<SystemHealth>(enabled ? "/api/admin/dashboard/system" : null, dashboardConfig);
}

export function useAdminTransferSummary(enabled: boolean) {
  return usePrivateApi<TransferSummary>(enabled ? "/api/admin/dashboard/transfers" : null, dashboardConfig);
}
