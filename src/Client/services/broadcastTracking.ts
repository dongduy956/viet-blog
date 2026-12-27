import { usePrivateApi } from "@/libs/api";

export interface TrackedRecipient {
  position: number;
  status: "sent" | "failed" | "sending";
  sentAt?: string;
  webTracking?: boolean;
  opens?: number;
  clicks?: number;
  replies?: number;
  rating?: number;
  feedback?: string;
  firstClick?: string;
  firstOpen?: string;
  lastActivity?: string;
  lastReply?: string;
}

export interface TrackedLink {
  url: string;
  recipients: number;
  visitors?: number;
  clicks?: number;
}

export interface BroadcastTrackingReport {
  recipients?: TrackedRecipient[];
  links?: TrackedLink[];
  days?: ActivityDay[];
}

export interface ActivityDay {
  date: string;
  opens?: number;
  clicks?: number;
  replies?: number;
}

export function useBroadcastTracking(broadcastId?: string) {
  return usePrivateApi<BroadcastTrackingReport>(
    broadcastId ? `/api/notifications/broadcasts/${encodeURIComponent(broadcastId)}/tracking` : null,
    { refreshInterval: 30000, revalidateOnFocus: true },
  );
}

export function percentage(count: number, total: number) {
  return total > 0 ? 100 * count / total : null;
}

export function summarizeTracking(rows: TrackedRecipient[]) {
  const sent = rows.filter(row => row.status === "sent");
  const opened = sent.filter(row => row.opens);
  const ratings = sent.flatMap(row => row.rating ? [row.rating] : []);
  return {
    sent: sent.length,
    web: sent.filter(row => row.webTracking).length,
    failed: rows.filter(row => row.status === "failed").length,
    opened: opened.length,
    clicked: sent.filter(row => row.clicks).length,
    responded: sent.filter(row => row.replies).length,
    engaged: sent.filter(row => row.opens || row.clicks || row.replies).length,
    opens: sent.reduce((sum, row) => sum + (row.opens ?? 0), 0),
    clicks: sent.reduce((sum, row) => sum + (row.clicks ?? 0), 0),
    replies: sent.reduce((sum, row) => sum + (row.replies ?? 0), 0),
    ctor: percentage(opened.filter(row => row.clicks).length, opened.length),
    averageRating: ratings.length ? ratings.reduce((a, b) => a + b, 0) / ratings.length : null,
  };
}
