import type { Locale } from "@/locales/dictionary";
import type {
  AdminBroadcastDashboard,
  AdminContentDashboard,
  AdminIdentityDashboard,
  AdminMediaDashboard,
  AdminShortLinkDashboard,
  AdminNotificationDashboard,
  SystemHealth,
  TransferSummary,
} from "@/services/dashboardService";

/** "info" means there is nothing to judge yet, for example on a new site. */
export type ReportTone = "good" | "info" | "warning" | "bad";

export interface Verdict {
  tone: ReportTone;
  text: string;
}

export interface AttentionItem extends Verdict {
  key: string;
  href: string;
  action: string;
}

// Below this a few more or fewer look like a large percentage.
const SMALL_BASE = 20;
const WORRYING_DROP = 0.8;

const SERVICE_NAMES: Record<string, { vi: string; en: string }> = {
  Auth: { vi: "Đăng nhập", en: "Sign-in" },
  Post: { vi: "Bài viết", en: "Posts" },
  Media: { vi: "Lưu trữ tệp", en: "File storage" },
  Notification: { vi: "Thông báo và email", en: "Notifications and email" },
  Jobs: { vi: "Tác vụ nền", en: "Background jobs" },
  Reporting: { vi: "Báo cáo", en: "Reports" },
  Assistant: { vi: "Trợ lý AI", en: "AI assistant" },
};

// The Gateway leaves out zeros and empty lists, so every figure may be missing.
export function sumDays<T>(days: T[] | undefined, key: keyof T) {
  return (days ?? []).reduce((total, day) => total + Number(day[key] ?? 0), 0);
}

export function formatNumber(value: number | undefined, locale: Locale) {
  return new Intl.NumberFormat(locale === "vi" ? "vi-VN" : "en-US").format(value ?? 0);
}

export function formatBytes(value: number | undefined, locale: Locale) {
  if (!value || value < 0) return "0 B";
  const units = ["B", "KB", "MB", "GB", "TB"];
  const exponent = Math.min(Math.floor(Math.log(value) / Math.log(1024)), units.length - 1);
  const amount = value / 1024 ** exponent;
  return `${new Intl.NumberFormat(locale === "vi" ? "vi-VN" : "en-US", {
    maximumFractionDigits: amount >= 10 ? 1 : 2,
  }).format(amount)} ${units[exponent]}`;
}

/** "image/svg+xml" becomes "Ảnh SVG". Unknown types stay as they are. */
export function fileTypeName(mimeType: string, locale: Locale) {
  const [family, format = ""] = mimeType.split("/");
  const names: Record<string, string> = locale === "vi"
    ? { image: "Ảnh", video: "Video", audio: "Âm thanh" }
    : { image: "Image", video: "Video", audio: "Audio" };
  if (mimeType === "application/pdf") return "PDF";
  return names[family] ? `${names[family]} ${format.split("+")[0].toUpperCase()}` : mimeType;
}

export function serviceName(service: string, locale: Locale) {
  return SERVICE_NAMES[service]?.[locale] ?? service;
}

/** Compares a period with the equally long one before it, in words. */
export function changeText(current: number, previous: number, days: number, locale: Locale) {
  const delta = current - previous;
  const before = locale === "vi" ? `${days} ngày trước đó` : `the previous ${days} days`;
  if (delta === 0) return locale === "vi" ? `Bằng ${before}` : `Same as ${before}`;

  const percent = Math.round((Math.abs(delta) / previous) * 100);
  const readable = previous >= SMALL_BASE && percent >= 1 && percent <= 200;
  const amount = readable ? `${percent}%` : formatNumber(Math.abs(delta), locale);
  return locale === "vi"
    ? `${delta > 0 ? "Tăng" : "Giảm"} ${amount} so với ${before}`
    : `${delta > 0 ? "Up" : "Down"} ${amount} from ${before}`;
}

/** The line under a figure, and which way its arrow points. */
export function comparison(current: number, previous: number, days: number, locale: Locale) {
  return { note: changeText(current, previous, days, locale), trend: current - previous };
}

function fellSharply(current: number, previous: number) {
  return previous >= SMALL_BASE && current < previous * WORRYING_DROP;
}

function lowerFirst(text: string) {
  return text.charAt(0).toLowerCase() + text.slice(1);
}

export function postsVerdict(data: AdminContentDashboard, days: number, locale: Locale): Verdict {
  const vi = locale === "vi";
  const views = sumDays(data.activity, "viewCount");
  const posts = sumDays(data.activity, "postCount");
  const previous = data.previousTotals?.viewCount ?? 0;
  const count = formatNumber(views, locale);

  if (fellSharply(views, previous)) {
    const change = lowerFirst(changeText(views, previous, days, locale));
    return { tone: "warning", text: vi ? `Lượt xem đang giảm: còn ${count} lượt, ${change}.` : `Views are falling: ${count} views, ${change}.` };
  }
  if (!views && !posts) {
    return { tone: "info", text: vi ? `Chưa có lượt xem hay bài mới trong ${days} ngày qua.` : `No views or new posts in the last ${days} days.` };
  }
  return {
    tone: "good",
    text: vi
      ? `Có ${count} lượt xem và ${formatNumber(posts, locale)} bài mới trong ${days} ngày qua.`
      : `${count} views and ${formatNumber(posts, locale)} new posts in the last ${days} days.`,
  };
}

export function commentsVerdict(data: AdminContentDashboard, locale: Locale): Verdict {
  const vi = locale === "vi";
  const late = data.pendingOver24Hours ?? 0;
  const pending = data.pendingComments ?? 0;
  if (late > 0) {
    return { tone: "warning", text: vi ? `Có ${formatNumber(late, locale)} bình luận chờ duyệt quá 24 giờ.` : `${formatNumber(late, locale)} comments have waited over 24 hours for review.` };
  }
  if (pending > 0) {
    return { tone: "good", text: vi ? `Có ${formatNumber(pending, locale)} bình luận chờ duyệt, chưa bình luận nào quá 24 giờ.` : `${formatNumber(pending, locale)} comments are waiting, none over 24 hours.` };
  }
  return { tone: "good", text: vi ? "Không còn bình luận nào chờ duyệt." : "No comments are waiting for review." };
}

export function membersVerdict(data: AdminIdentityDashboard, days: number, locale: Locale): Verdict {
  const vi = locale === "vi";
  const added = data.newUsersInPeriod ?? 0;
  const previous = data.previousNewUsers ?? 0;
  const count = formatNumber(added, locale);
  const change = lowerFirst(changeText(added, previous, days, locale));
  if (fellSharply(added, previous)) {
    return { tone: "warning", text: vi ? `Thành viên mới đang giảm: ${count} người, ${change}.` : `Fewer people are joining: ${count} new members, ${change}.` };
  }
  if (!added) {
    return { tone: "info", text: vi ? `Chưa có thành viên mới trong ${days} ngày qua.` : `No new members in the last ${days} days.` };
  }
  return { tone: "good", text: vi ? `Có ${count} thành viên mới trong ${days} ngày qua, ${change}.` : `${count} new members in the last ${days} days, ${change}.` };
}

export function audienceTotals(data: AdminNotificationDashboard) {
  const previous = data.previousTotals;
  return {
    joined: (data.newsletterSubscribersInPeriod ?? 0) + (data.telegramSubscribersInPeriod ?? 0),
    left: sumDays(data.activity, "newsletterUnsubscriptions") + sumDays(data.activity, "telegramUnsubscriptions"),
    previousJoined: (previous?.newsletterSubscriptions ?? 0) + (previous?.telegramSubscriptions ?? 0),
    previousLeft: (previous?.newsletterUnsubscriptions ?? 0) + (previous?.telegramUnsubscriptions ?? 0),
  };
}

function failedBroadcastsText(broadcasts: AdminBroadcastDashboard, locale: Locale) {
  const count = formatNumber(broadcasts.failedBroadcasts, locale);
  return locale === "vi" ? `Có ${count} đợt gửi tin bị lỗi.` : `${count} broadcasts failed.`;
}

function refusedRecipientsText(broadcasts: AdminBroadcastDashboard, locale: Locale) {
  const count = formatNumber(broadcasts.failedRecipients, locale);
  return locale === "vi" ? `Có ${count} lượt gửi tin không được tiếp nhận.` : `${count} messages were not accepted for sending.`;
}

export function broadcastsVerdict(
  audience: AdminNotificationDashboard,
  broadcasts: AdminBroadcastDashboard,
  days: number,
  locale: Locale,
): Verdict {
  const vi = locale === "vi";
  if ((broadcasts.failedBroadcasts ?? 0) > 0) return { tone: "bad", text: failedBroadcastsText(broadcasts, locale) };
  if ((broadcasts.failedRecipients ?? 0) > 0) return { tone: "warning", text: refusedRecipientsText(broadcasts, locale) };

  const { joined, left } = audienceTotals(audience);
  const receiving = audience.activeAudience ?? 0;
  if (left > joined) {
    return {
      tone: "warning",
      text: vi
        ? `Số ngừng nhận tin (${formatNumber(left, locale)}) nhiều hơn số đăng ký mới (${formatNumber(joined, locale)}) trong ${days} ngày qua.`
        : `More people stopped (${formatNumber(left, locale)}) than subscribed (${formatNumber(joined, locale)}) in the last ${days} days.`,
    };
  }
  if (!receiving) return { tone: "info", text: vi ? "Chưa có ai đăng ký nhận tin." : "Nobody has subscribed yet." };
  return {
    tone: "good",
    text: vi
      ? `Có ${formatNumber(receiving, locale)} lượt đăng ký đang nhận tin, không có đợt gửi nào lỗi.`
      : `${formatNumber(receiving, locale)} active subscriptions, no failed broadcasts.`,
  };
}

export function shortLinksVerdict(data: AdminShortLinkDashboard, days: number, locale: Locale): Verdict {
  const vi = locale === "vi";
  if (!data.totalLinks) return { tone: "info", text: vi ? "Chưa có link rút gọn." : "No short links yet." };
  const active = formatNumber(data.activeLinks, locale);
  const opens = formatNumber(data.opensInPeriod, locale);
  return {
    tone: data.activeLinks ? "good" : "info",
    text: vi
      ? `${active} link đang bật và còn hạn. Có ${opens} lượt mở trong ${days} ngày qua.`
      : `${active} active links. ${opens} opens over the last ${days} days.`,
  };
}

export function mediaVerdict(data: AdminMediaDashboard, days: number, locale: Locale): Verdict {
  const vi = locale === "vi";
  if (!data.totalFiles) return { tone: "info", text: vi ? "Thư viện chưa có tệp nào." : "The library has no files yet." };
  const size = formatBytes(data.totalBytes, locale);
  const added = formatBytes(data.bytesInPeriod, locale);
  return {
    tone: "good",
    text: vi
      ? `Thư viện đang chiếm ${size}, tăng thêm ${added} trong ${days} ngày qua.`
      : `The library uses ${size}, with ${added} added in the last ${days} days.`,
  };
}

function downServices(health: SystemHealth | undefined) {
  return (health?.services ?? []).filter(service => service.status !== "healthy");
}

function downServicesText(health: SystemHealth, locale: Locale) {
  const names = downServices(health).map(service => serviceName(service.service, locale)).join(", ");
  return locale === "vi" ? `Dịch vụ không hoạt động: ${names}.` : `Services not working: ${names}.`;
}

function failedTransfersText(transfers: TransferSummary, locale: Locale) {
  const count = formatNumber(transfers.failed, locale);
  return locale === "vi" ? `Có ${count} lần nhập hoặc xuất dữ liệu bị lỗi.` : `${count} imports or exports failed.`;
}

/** Undefined when a missing source makes it impossible to say that all is well. */
export function systemVerdict(
  health: SystemHealth | undefined,
  transfers: TransferSummary | undefined,
  locale: Locale,
): Verdict | undefined {
  if (health && downServices(health).length > 0) return { tone: "bad", text: downServicesText(health, locale) };
  if ((transfers?.failed ?? 0) > 0) return { tone: "warning", text: failedTransfersText(transfers!, locale) };
  if (!health?.services?.length || !transfers) return undefined;
  return {
    tone: "good",
    text: locale === "vi"
      ? `Cả ${health.services.length} dịch vụ đang chạy, không có tác vụ nào lỗi.`
      : `All ${health.services.length} services are running and no job failed.`,
  };
}

/** What someone has to act on, most serious first. */
export function attentionItems(
  { content, broadcasts, health, transfers }: {
    content?: AdminContentDashboard;
    broadcasts?: AdminBroadcastDashboard;
    health?: SystemHealth;
    transfers?: TransferSummary;
  },
  locale: Locale,
): AttentionItem[] {
  const vi = locale === "vi";
  const items: AttentionItem[] = [];
  if (health && downServices(health).length > 0) {
    items.push({
      key: "services", tone: "bad", text: downServicesText(health, locale),
      href: "/admin/reports/system", action: vi ? "Xem dịch vụ" : "View services",
    });
  }
  if (broadcasts && (broadcasts.failedBroadcasts ?? 0) > 0) {
    items.push({
      key: "broadcasts", tone: "bad", text: failedBroadcastsText(broadcasts, locale),
      href: "/admin/broadcasts", action: vi ? "Xem đợt gửi" : "View broadcasts",
    });
  } else if (broadcasts && (broadcasts.failedRecipients ?? 0) > 0) {
    items.push({
      key: "broadcasts", tone: "warning", text: refusedRecipientsText(broadcasts, locale),
      href: "/admin/broadcasts", action: vi ? "Xem đợt gửi" : "View broadcasts",
    });
  }
  if (content && (content.pendingOver24Hours ?? 0) > 0) {
    items.push({
      ...commentsVerdict(content, locale), key: "comments",
      href: "/admin/comments", action: vi ? "Duyệt bình luận" : "Review comments",
    });
  }
  if (transfers && (transfers.failed ?? 0) > 0) {
    items.push({
      key: "transfers", tone: "warning", text: failedTransfersText(transfers, locale),
      href: "/admin/reports/system", action: vi ? "Xem lỗi" : "View errors",
    });
  }
  return items;
}
