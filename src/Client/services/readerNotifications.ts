import useSWRInfinite from "swr/infinite";
import { translations, type Locale } from "@/locales/dictionary";
import { privateApi } from "@/libs/api";

export const READER_NOTIFICATIONS_PATH = "/api/notifications/me";

export interface ReaderNotification {
    id: number;
    kind: "comment_reply" | "post_comment" | "followed_post" | "comment_like" | "new_follower" | (string & {});
    actorName?: string;
    title?: string;
    url: string;
    createdAt: string;
    isRead?: boolean;
}

export interface ReaderNotificationCatalog {
    notifications?: ReaderNotification[];
    unreadCount?: number;
    hasMore?: boolean;
}

export type ReadTarget = { ids: number[] } | { upToId: number };

export function notificationPageUrl(unreadOnly: boolean, previous?: ReaderNotificationCatalog | null) {
    const cursor = previous?.notifications?.at(-1)?.id;
    if (previous && (!previous.hasMore || !cursor)) return null;
    const params = new URLSearchParams({ limit: "10" });
    if (unreadOnly) params.set("unreadOnly", "true");
    if (cursor) params.set("beforeId", String(cursor));
    return `${READER_NOTIFICATIONS_PATH}?${params}`;
}

export function useReaderNotifications(userId: number, unreadOnly: boolean) {
    // Identity partitions the SWR cache. The server always takes the recipient from the session.
    return useSWRInfinite(
        (_, previous: ReaderNotificationCatalog | null) => {
            const path = notificationPageUrl(unreadOnly, previous);
            return path ? [path, userId] as const : null;
        },
        async ([path]: readonly [string, number]) =>
            (await privateApi.get<ReaderNotificationCatalog>(path)).data,
        {
            refreshInterval: 60_000,
            revalidateOnFocus: true,
            shouldRetryOnError: false,
            // Rebuild cursors when the first page shifts, including reads in another tab.
            revalidateAll: true,
        });
}

export async function markReaderNotificationsRead(target: ReadTarget) {
    const response = await privateApi.post<{ unreadCount?: number }>(`${READER_NOTIFICATIONS_PATH}/read`, target);
    return response.data?.unreadCount ?? 0;
}

export function applyRead(pages: ReaderNotificationCatalog[], target: ReadTarget, unreadCount: number) {
    return pages.map(page => ({
        ...page,
        unreadCount,
        notifications: page.notifications?.map(item => {
            const read = "ids" in target ? target.ids.includes(item.id) : item.id <= target.upToId;
            return read ? { ...item, isRead: true } : item;
        }),
    }));
}

export function notificationText(item: Pick<ReaderNotification, "kind" | "actorName">, locale: Locale) {
    const labels = translations[locale].readerNotifications;
    const name = item.actorName?.trim() || labels.reader;
    switch (item.kind) {
        case "comment_reply": return `${name} ${labels.reply}`;
        case "post_comment": return `${name} ${labels.comment}`;
        case "followed_post": return `${name} ${labels.post}`;
        case "comment_like": return `${name} ${labels.like}`;
        case "new_follower": return `${name} ${labels.follow}`;
        default: return labels.other;
    }
}
