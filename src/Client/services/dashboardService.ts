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
  loggedInUsersInPeriod: number;
  totalRoles: number;
  activeRoles: number;
  systemRoles: number;
  privilegedRoles: number;
  activity: IdentityActivityDay[];
  topRoles: RoleUsageSummary[];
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

export function useAdminContentDashboard(enabled: boolean, days = 30, topLimit = 5) {
  return usePrivateApi<AdminContentDashboard>(
    enabled
      ? dashboardKey("/api/admin/dashboard/content", days, "topLimit", topLimit)
      : null,
    dashboardConfig,
  );
}

export function useAdminIdentityDashboard(enabled: boolean, days = 30, topLimit = 5) {
  return usePrivateApi<AdminIdentityDashboard>(
    enabled
      ? dashboardKey("/api/admin/dashboard/identity", days, "topLimit", topLimit)
      : null,
    dashboardConfig,
  );
}

export function useAdminMediaDashboard(enabled: boolean, days = 30, topLimit = 5) {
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

export function useAdminBroadcastDashboard(enabled: boolean, days = 30, recentLimit = 5) {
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
