"use client";

import { useRef, useState } from "react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { App, Popover } from "antd";
import {
  BellOutlined, CheckOutlined, CommentOutlined, FileTextOutlined, HeartOutlined,
  MessageOutlined, ReloadOutlined, UserAddOutlined,
} from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import {
  applyRead, markReaderNotificationsRead, notificationText, useReaderNotifications, type ReadTarget,
} from "@/services/readerNotifications";

function focusPanel(element: HTMLElement | null) {
  element?.focus({ preventScroll: true });
}

function eventIcon(kind: string) {
  switch (kind) {
    case "post_comment": return <MessageOutlined />;
    case "comment_reply": return <CommentOutlined />;
    case "comment_like": return <HeartOutlined />;
    case "followed_post": return <FileTextOutlined />;
    case "new_follower": return <UserAddOutlined />;
    default: return <BellOutlined />;
  }
}

const action = "inline-flex min-h-10 cursor-pointer items-center justify-center gap-1.5 rounded-full px-2 text-[13px] font-semibold text-primary-ink hover:bg-(--primary-light) disabled:opacity-50";

export function NotificationBell({ className, userId }: { className: string; userId: number }) {
  const { dict, locale } = useLanguage();
  const labels = dict.readerNotifications;
  const { message } = App.useApp();
  const pathname = usePathname();
  const trigger = useRef<HTMLButtonElement>(null);
  const [open, setOpen] = useState(false);
  const [unreadOnly, setUnreadOnly] = useState(false);
  const [saving, setSaving] = useState(false);
  const query = useReaderNotifications(userId, unreadOnly);
  const pages = query.data;
  const items = pages?.flatMap(page => page.notifications ?? []).filter(item => !unreadOnly || !item.isRead) ?? [];
  const unread = pages?.[0]?.unreadCount ?? 0;
  const status = unread ? `${unread} ${labels.count}` : labels.none;
  const hasMore = pages?.at(-1)?.hasMore;
  const loadingMore = query.isValidating && query.size > (pages?.length ?? 0);

  function refresh() {
    void query.mutate().catch(() => undefined);
  }

  function changeOpen(next: boolean) {
    setOpen(next);
    if (next) refresh();
    else if (query.size > 1) void query.setSize(1).catch(() => undefined);
  }

  async function markRead(target: ReadTarget) {
    setSaving(true);
    try {
      const remaining = await markReaderNotificationsRead(target);
      // Keep the confirmed read state even if refreshing the list fails.
      await query.mutate(current => current && applyRead(current, target, remaining), { revalidate: false });
      refresh();
    } catch {
      message.error(labels.failed);
    } finally {
      setSaving(false);
    }
  }

  const content = (
    <section role="dialog" aria-label={dict.nav.notifications} tabIndex={-1}
      ref={focusPanel}
      onKeyDown={event => {
        if (event.key === "Escape") {
          changeOpen(false);
          trigger.current?.focus();
        }
      }}
      className="flex max-h-[min(72dvh,36rem)] w-[min(24rem,calc(100vw-3rem))] flex-col text-foreground outline-none!">
      <div className="flex items-center justify-between gap-1 px-1">
        <h2 className="text-base font-bold">{dict.nav.notifications}</h2>
        <button type="button" onClick={refresh} aria-label={labels.refresh} disabled={query.isValidating}
          className={`${action} size-10`}>
          <ReloadOutlined aria-hidden spin={query.isValidating} />
        </button>
      </div>
      <div className="flex flex-wrap items-center gap-1 border-b border-(--border-subtle) pb-2">
        {[false, true].map(filter => (
          <button key={String(filter)} type="button" aria-pressed={filter === unreadOnly}
            disabled={saving} onClick={() => setUnreadOnly(filter)}
            className={`${action} ${filter === unreadOnly ? "bg-(--primary-light)" : "text-text-secondary!"}`}>
            {filter ? labels.unread : labels.all}
          </button>
        ))}
        {unread > 0 && items.length > 0 && (
          <button type="button" disabled={saving} aria-label={labels.markAllLabel} title={labels.markAllLabel}
            onClick={() => void markRead({ upToId: items[0].id })} className={`${action} ml-auto`}>
            <CheckOutlined aria-hidden />{labels.markAll}
          </button>
        )}
      </div>
      <div key={String(unreadOnly)} className="min-h-0 flex-1 overflow-y-auto overscroll-contain">
        {query.error && (
          <div role="alert" className="p-3 text-center text-sm">
            <p>{labels.refreshError}</p>
            <button type="button" onClick={refresh} className={action}>{dict.common.retry}</button>
          </div>
        )}
        {!pages && query.isLoading && <p role="status" className="py-6 text-center text-sm">{dict.common.loadingData}</p>}
        {pages && !items.length && !query.error && !hasMore && (
          <div className="px-4 py-8 text-center">
            <BellOutlined aria-hidden className="text-2xl text-primary-ink" />
            <p className="mt-2 font-semibold">{unreadOnly ? labels.none : labels.empty}</p>
            {unreadOnly ? (
              <button type="button" onClick={() => setUnreadOnly(false)} className={action}>{labels.all}</button>
            ) : (
              <>
                <p className="mt-1 text-sm leading-relaxed text-text-secondary">{labels.hint}</p>
                <Link href="/authors" onClick={() => changeOpen(false)} className={`${action} mt-2 text-primary-ink!`}>
                  {labels.authors}
                </Link>
              </>
            )}
          </div>
        )}
        <ul className="divide-y divide-(--border-subtle)">
          {items.map(item => (
            <li key={item.id} className="flex items-center hover:bg-(--surface-muted)">
              <Link href={item.url} prefetch={false} className="flex min-w-0 flex-1 gap-3 rounded-xl px-2 py-3 text-foreground!"
                onClick={event => {
                  changeOpen(false);
                  if (!item.isRead) void markRead({ ids: [item.id] });
                  // The discussion listens to hashchange for jumps within the current article.
                  if (item.url.includes("#") && item.url.split("#")[0] === pathname &&
                      !event.metaKey && !event.ctrlKey && !event.shiftKey && !event.altKey) {
                    event.preventDefault();
                    window.location.hash = item.url.split("#")[1];
                  }
                }}>
                <span aria-hidden className={`grid size-9 shrink-0 place-items-center rounded-full text-base ${item.isRead ? "bg-(--surface-muted) text-text-secondary" : "bg-(--primary-light) text-primary-ink"}`}>
                  {eventIcon(item.kind)}
                </span>
                <span className="min-w-0">
                  <span className={`block text-sm leading-snug wrap-anywhere ${item.isRead ? "" : "font-semibold"}`}>
                    {!item.isRead && <span className="sr-only">{labels.unread}. </span>}{notificationText(item, locale)}
                  </span>
                  {item.title && <span className="mt-0.5 line-clamp-2 text-[13px] leading-snug wrap-anywhere text-text-secondary">{item.title}</span>}
                  <time dateTime={item.createdAt} className="mt-1 block text-xs text-text-secondary">
                    {new Date(item.createdAt).toLocaleString(locale, { dateStyle: "short", timeStyle: "short" })}
                  </time>
                </span>
              </Link>
              {!item.isRead && (
                <button type="button" disabled={saving} title={labels.mark}
                  aria-label={`${labels.mark}. ${notificationText(item, locale)} ${item.title ?? ""}`}
                  onClick={() => void markRead({ ids: [item.id] })} className={`${action} group size-10 shrink-0`}>
                  <span aria-hidden className="size-2 rounded-full bg-primary-ink group-hover:hidden group-focus-visible:hidden" />
                  <CheckOutlined aria-hidden className="hidden! group-hover:inline-flex! group-focus-visible:inline-flex!" />
                </button>
              )}
            </li>
          ))}
        </ul>
        {hasMore && !query.error && (
          <button type="button" disabled={query.isValidating || saving}
            onClick={() => void query.setSize(query.size + 1).catch(() => undefined)} className={`${action} w-full`}>
            {loadingMore ? dict.common.loadingMore : labels.more}
          </button>
        )}
      </div>
    </section>
  );

  return (
    <>
      <span role="status" aria-atomic="true" className="sr-only">{pages ? status : ""}</span>
      <Popover open={open} trigger="click" placement="bottom" content={content} destroyOnHidden onOpenChange={changeOpen}>
        <button ref={trigger} type="button" aria-label={pages ? `${dict.nav.notifications}. ${status}` : dict.nav.notifications}
          aria-haspopup="dialog" aria-expanded={open} className={`relative ${className}`}>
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
