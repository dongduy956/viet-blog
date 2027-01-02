import type { Locale } from "@/locales/dictionary";
import { privateApi, usePrivateApi } from "@/libs/api";

export const READER_NOTIFICATIONS_PATH = "/api/notifications/me";

export interface ReaderNotification {
    id: number;
    kind: "comment_reply" | "post_comment" | "followed_post" | (string & {});
    actorName?: string;
    title: string;
    url: string;
    createdAt: string;
    isRead?: boolean;
}

export interface ReaderNotificationCatalog {
    notifications?: ReaderNotification[];
    unreadCount?: number;
    hasMore?: boolean;
}

/** New notifications appear within a minute while the page is open. */
export function useReaderNotifications(enabled: boolean) {
    return usePrivateApi<ReaderNotificationCatalog>(enabled ? `${READER_NOTIFICATIONS_PATH}?limit=10` : null, {
        refreshInterval: 60_000,
        revalidateOnFocus: true,
        shouldRetryOnError: false,
    });
}

export async function loadReaderNotifications(beforeId: number) {
    const response = await privateApi.get<ReaderNotificationCatalog>(
        `${READER_NOTIFICATIONS_PATH}?limit=10&beforeId=${beforeId}`);
    return response.data;
}

export async function markReaderNotificationsRead(target: { ids: number[] } | { upToId: number }) {
    await privateApi.post(`${READER_NOTIFICATIONS_PATH}/read`, target);
}

export function notificationText(item: Pick<ReaderNotification, "kind" | "actorName">, locale: Locale) {
    const vi = locale === "vi";
    const name = item.actorName?.trim() || (vi ? "Một độc giả" : "A reader");
    if (item.kind === "comment_reply") return vi ? `${name} đã trả lời bình luận của bạn` : `${name} replied to your comment`;
    if (item.kind === "post_comment") return vi ? `${name} đã bình luận về bài viết của bạn` : `${name} commented on your post`;
    return vi ? `${name} vừa đăng bài mới` : `${name} published a new post`;
}
