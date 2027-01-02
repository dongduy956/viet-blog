import { expect, test } from "bun:test";
import {
    applyRead, notificationPageUrl, notificationText, type ReaderNotification,
} from "../../src/Client/services/readerNotifications";

const news = (id: number): ReaderNotification => ({
    id, kind: "comment_like", createdAt: "2027-01-02T09:00:00Z", url: "/posts/one#comment-1",
});

test("the unread filter stays on every page and stops at the last cursor", () => {
    expect(notificationPageUrl(false)).toBe("/api/notifications/me?limit=10");
    expect(notificationPageUrl(true, { notifications: [news(5), news(3)], hasMore: true }))
        .toBe("/api/notifications/me?limit=10&unreadOnly=true&beforeId=3");
    expect(notificationPageUrl(false, { notifications: [news(1)] })).toBeNull();
    expect(notificationPageUrl(true, {})).toBeNull();
});

test("server-confirmed reads apply across pages without consuming newer notifications", () => {
    const pages = [{ notifications: [news(4), news(3)] }, { notifications: [news(2), news(1)] }];
    const one = applyRead(pages, { ids: [2] }, 3);
    expect(one[0].unreadCount).toBe(3);
    expect(one[1].notifications?.map(item => !!item.isRead)).toEqual([true, false]);
    const all = applyRead(one, { upToId: 3 }, 1);
    expect(all.flatMap(page => page.notifications?.map(item => !!item.isRead))).toEqual([false, true, true, true]);
    expect(all[0].unreadCount).toBe(1);
    expect(pages[1].notifications[0].isRead).toBeUndefined();
});

test("likes, follows and unrecognized events have distinct labels in both languages", () => {
    expect(notificationText({ kind: "new_follower", actorName: " Mai " }, "vi")).toBe("Mai đã bắt đầu theo dõi bạn");
    expect(notificationText({ kind: "new_follower", actorName: "Mai" }, "en")).toBe("Mai started following you");
    expect(notificationText({ kind: "comment_like" }, "vi")).toBe("Một độc giả đã thích bình luận của bạn");
    expect(notificationText({ kind: "comment_like" }, "en")).toBe("A reader liked your comment");
    expect(notificationText({ kind: "future" }, "vi")).toBe("Bạn có thông báo mới");
    expect(notificationText({ kind: "future" }, "en")).toBe("You have a new notification");
});
