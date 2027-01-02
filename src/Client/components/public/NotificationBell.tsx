"use client";

import { useState } from "react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { App, Popover } from "antd";
import { BellOutlined, CheckOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import {
  loadReaderNotifications, markReaderNotificationsRead, notificationText, useReaderNotifications, type ReaderNotification,
} from "@/services/readerNotifications";
import { PublicRequestState } from "./PublicRequestState";

/** Only mounted for a signed-in reader. */
export function NotificationBell({ className }: { className: string }) {
  const { dict, locale } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const { message } = App.useApp();
  const pathname = usePathname();
  const query = useReaderNotifications(true);
  const [open, setOpen] = useState(false);
  const [older, setOlder] = useState<{ items: ReaderNotification[]; hasMore: boolean } | null>(null);
  const [loading, setLoading] = useState(false);
  const latest = query.data?.notifications ?? [];
  const items = [...latest, ...(older?.items ?? []).filter(item => !latest.some(other => other.id === item.id))];
  const hasMore = older ? older.hasMore : !!query.data?.hasMore;
  const unread = query.data?.unreadCount ?? 0;
  const status = unread ? t(`${unread} thông báo chưa đọc`, `${unread} unread notifications`) : t("Không có thông báo chưa đọc", "No unread notifications");

  async function markRead(target: { ids: number[] } | { upToId: number }) {
    try {
      await markReaderNotificationsRead(target);
      const isRead = (item: ReaderNotification) => "ids" in target ? target.ids.includes(item.id) : item.id <= target.upToId;
      setOlder(current => current && { ...current, items: current.items.map(item => isRead(item) ? { ...item, isRead: true } : item) });
      await query.mutate();
    } catch {
      if ("upToId" in target) message.error(t("Chưa đánh dấu được là đã đọc.", "The notifications were not marked as read."));
    }
  }

  async function showOlder() {
    if (loading || !items.length) return;
    setLoading(true);
    try {
      const page = await loadReaderNotifications(items[items.length - 1].id);
      setOlder(current => ({ items: [...current?.items ?? [], ...page.notifications ?? []], hasMore: !!page.hasMore }));
    } catch {
      message.error(dict.common.loadMoreFailed);
    } finally {
      setLoading(false);
    }
  }

  const content = (
    <div className="flex max-h-[min(70vh,34rem)] w-[min(23rem,calc(100vw-2rem))] flex-col">
      <div className="flex min-h-11 items-center justify-between gap-3 border-b border-(--border-subtle) pb-2">
        <h2 className="text-base font-bold">{dict.nav.notifications}</h2>
        {unread > 0 && items.length > 0 && (
          <button type="button" onClick={() => void markRead({ upToId: items[0].id })}
            className="inline-flex min-h-11 cursor-pointer items-center gap-1.5 rounded-full px-3 text-[13px] font-semibold text-primary-ink hover:bg-(--primary-light)">
            <CheckOutlined aria-hidden />{t("Đánh dấu đã đọc", "Mark all as read")}
          </button>
        )}
      </div>
      <div className="min-h-0 flex-1 overflow-y-auto overscroll-contain">
        {!query.data && <PublicRequestState loading={query.isLoading} error={query.error} onRetry={() => void query.mutate().catch(() => undefined)} />}
        {query.data && !items.length && (
          <div className="px-4 py-8 text-center">
            <BellOutlined aria-hidden className="text-2xl text-primary-ink" />
            <p className="mt-2 font-semibold">{t("Chưa có thông báo nào", "No notifications yet")}</p>
            <p className="mt-1 text-sm leading-relaxed text-text-secondary">
              {t("Theo dõi tác giả để biết khi họ đăng bài mới.", "Follow an author to hear about new posts.")}
            </p>
            <Link href="/authors" onClick={() => setOpen(false)} className="mt-2 inline-flex min-h-11 items-center font-semibold text-primary-ink! hover:underline">
              {t("Xem các tác giả", "See the authors")}
            </Link>
          </div>
        )}
        <ul className="divide-y divide-(--border-subtle)">
          {items.map(item => (
            <li key={item.id}>
              <Link href={item.url} className="flex gap-3 rounded-xl px-2 py-3 text-foreground! hover:bg-(--surface-muted)"
                onClick={event => {
                  setOpen(false);
                  if (!item.isRead) void markRead({ ids: [item.id] });
                  // A plain jump tells the comments on this page which one to show.
                  if (item.url.split("#")[0] === pathname && !event.metaKey && !event.ctrlKey && !event.shiftKey) {
                    event.preventDefault();
                    window.location.assign(item.url);
                  }
                }}>
                <span aria-hidden className={`mt-2 size-2 shrink-0 rounded-full ${item.isRead ? "bg-transparent" : "bg-primary-ink"}`} />
                <span className="min-w-0">
                  <span className={`block text-sm leading-snug wrap-anywhere ${item.isRead ? "" : "font-semibold"}`}>
                    {!item.isRead && <span className="sr-only">{t("Chưa đọc: ", "Unread: ")}</span>}{notificationText(item, locale)}
                  </span>
                  <span className="mt-0.5 line-clamp-2 block text-[13px] leading-snug wrap-anywhere text-text-secondary">{item.title}</span>
                  <time dateTime={item.createdAt} className="mt-1 block text-xs text-text-secondary">
                    {new Date(item.createdAt).toLocaleString(locale, { dateStyle: "short", timeStyle: "short" })}
                  </time>
                </span>
              </Link>
            </li>
          ))}
        </ul>
        {hasMore && (
          <button type="button" disabled={loading} onClick={() => void showOlder()}
            className="min-h-11 w-full cursor-pointer text-sm font-semibold text-primary-ink hover:underline disabled:opacity-60">
            {loading ? dict.common.loadingMore : t("Xem thông báo cũ hơn", "Show older notifications")}
          </button>
        )}
      </div>
    </div>
  );

  return (
    <>
      <span role="status" aria-atomic="true" className="sr-only">{query.data ? status : ""}</span>
      <Popover open={open} trigger="click" placement="bottomRight" content={content} destroyOnHidden
        onOpenChange={next => {
          setOpen(next);
          if (next) void query.mutate().catch(() => undefined);
          else setOlder(null);
        }}>
        <button type="button" aria-label={`${dict.nav.notifications}. ${status}`} aria-haspopup="dialog" aria-expanded={open}
          onKeyDown={event => { if (event.key === "Escape") setOpen(false); }} className={`relative ${className}`}>
          <BellOutlined aria-hidden />
          {unread > 0 && (
            <span aria-hidden className="absolute top-0.5 right-0 grid h-5 min-w-5 place-items-center rounded-full bg-red-700 px-1 text-[11px] leading-none font-bold text-white tabular-nums">
              {unread > 99 ? "99+" : unread}
            </span>
          )}
        </button>
      </Popover>
    </>
  );
}
