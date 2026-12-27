import type { Locale } from "@/locales/dictionary";
import type { BroadcastChannel } from "@/services/broadcastService";

export const MAX_RECIPIENTS = 500;
export const TELEGRAM_MAX_MESSAGE_LENGTH = 4096;
export const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
export const TELEGRAM_USER_ID_PATTERN = /^\d+$/;

export const INITIAL_EMAIL_SUBJECT = "Bản tin mới dành cho {{ recipient.email }}";
export const INITIAL_TELEGRAM_SUBJECT = "Bài viết mới trên VietBlog";
export const INITIAL_TELEGRAM_CONTENT = `Xin chào {% if recipient.displayName != empty %}{{ recipient.displayName }}{% else %}bạn{% endif %},

Blog vừa có bài viết mới dành riêng cho bạn.

Xem chi tiết tại: https://example.com`;

export type EmailPresetId = "standard" | "announcement" | "digest";

export interface EmailVisualDraft {
  eyebrow: string;
  heading: string;
  body: string;
  ctaLabel: string;
  ctaUrl: string;
  footerNote: string;
}

export interface KnownRecipient {
  id: number;
  displayName?: string;
  label: string;
}

export interface LiquidSnippetItem {
  key: string;
  labelVi: string;
  labelEn: string;
  descVi: string;
  descEn: string;
  value: string;
}

export interface LiquidSnippetGroup {
  key: "recipient" | "broadcast" | "logic";
  titleVi: string;
  titleEn: string;
  items: LiquidSnippetItem[];
}

export const INITIAL_EMAIL_VISUAL_DRAFT: EmailVisualDraft = {
  eyebrow: "BẢN TIN MỚI",
  heading:
    "Xin chào {% if recipient.displayName != empty %}{{ recipient.displayName }}{% else %}bạn{% endif %},",
  body: "Đây là nội dung email dành riêng cho {{ recipient.email }}.\n\nBạn có thể chỉnh sửa trực tiếp các đoạn nội dung tại đây hoặc chuyển sang chế độ Mã HTML & Liquid khi cần tùy chỉnh bố cục sâu hơn.",
  ctaLabel: "Xem bài viết ngay",
  ctaUrl: "https://example.com",
  footerNote: "Bạn nhận được email này vì đã đăng ký nhận bản tin từ VietBlog.",
};

export const LIQUID_SNIPPET_GROUPS: LiquidSnippetGroup[] = [
  {
    key: "recipient",
    titleVi: "Người nhận",
    titleEn: "Recipient",
    items: [
      {
        key: "recipient-email",
        labelVi: "Email người nhận",
        labelEn: "Recipient email",
        descVi: "Địa chỉ email đang gửi tới",
        descEn: "Target email address",
        value: "{{ recipient.email }}",
      },
      {
        key: "recipient-address",
        labelVi: "Địa chỉ / Chat ID",
        labelEn: "Address / Chat ID",
        descVi: "Email hoặc Telegram user ID",
        descEn: "Email address or Telegram user ID",
        value: "{{ recipient.address }}",
      },
      {
        key: "recipient-name",
        labelVi: "Tên hiển thị",
        labelEn: "Display name",
        descVi: "Tên hiển thị người nhận (nếu có)",
        descEn: "Recipient display name (if set)",
        value: "{{ recipient.displayName }}",
      },
      {
        key: "recipient-id",
        labelVi: "Mã người đăng ký",
        labelEn: "Subscriber ID",
        descVi: "Mã tham chiếu của người đăng ký",
        descEn: "Subscriber reference ID",
        value: "{{ recipient.id }}",
      },
    ],
  },
  {
    key: "broadcast",
    titleVi: "Chiến dịch",
    titleEn: "Campaign",
    items: [
      {
        key: "broadcast-subject",
        labelVi: "Tiêu đề chiến dịch",
        labelEn: "Campaign subject",
        descVi: "Tiêu đề của chiến dịch",
        descEn: "Campaign subject line",
        value: "{{ broadcast.subject }}",
      },
      {
        key: "broadcast-channel",
        labelVi: "Kênh gửi",
        labelEn: "Channel",
        descVi: "Kênh gửi (email / telegram)",
        descEn: "Delivery channel (email / telegram)",
        value: "{{ broadcast.channel }}",
      },
      {
        key: "broadcast-created",
        labelVi: "Thời điểm tạo (UTC)",
        labelEn: "Created time (UTC)",
        descVi: "Mốc thời gian tạo chiến dịch",
        descEn: "Campaign creation timestamp",
        value: "{{ broadcast.createdAtUtc }}",
      },
    ],
  },
  {
    key: "logic",
    titleVi: "Điều kiện mẫu",
    titleEn: "Conditionals",
    items: [
      {
        key: "logic-greeting",
        labelVi: "Lời chào thông minh",
        labelEn: "Fallback greeting",
        descVi: "Hiện tên nếu có, ngược lại hiện 'bạn'",
        descEn: "Shows display name when present, fallback otherwise",
        value:
          "{% if recipient.displayName != empty %}{{ recipient.displayName }}{% else %}bạn{% endif %}",
      },
    ],
  },
];

const LIQUID_TAG_SPLIT_REGEX = /(\{\{[\s\S]*?\}\}|\{%[\s\S]*?%\})/g;
const LIQUID_ONLY_REGEX = /^\{\{[\s\S]+\}\}$/;

function escapeHtml(value: string): string {
  return value
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;")
    .replace(/'/g, "&#39;");
}

/**
 * Escapes plain text for safe HTML inclusion while leaving Liquid tags
 * (`{{ ... }}` and `{% ... %}`) untouched so expressions keep compiling.
 */
export function escapeTextPreservingLiquid(value: string): string {
  if (!value) return "";
  const parts = value.split(LIQUID_TAG_SPLIT_REGEX);
  return parts
    .map((part, index) => (index % 2 === 1 ? part : escapeHtml(part)))
    .join("");
}

/**
 * Allows only `http:`, `https:`, `mailto:`, or a Liquid expression (`{{ ... }}`).
 * Returns `null` for empty or unsafe schemes such as `javascript:` or `data:`.
 */
export function sanitizeEmailUrl(rawUrl: string): string | null {
  const trimmed = rawUrl.trim();
  if (!trimmed || /[\r\n]/.test(trimmed)) return null;
  if (LIQUID_ONLY_REGEX.test(trimmed)) return trimmed;

  try {
    const parsed = new URL(trimmed);
    if (
      parsed.protocol === "http:" ||
      parsed.protocol === "https:" ||
      parsed.protocol === "mailto:"
    ) {
      return trimmed;
    }
    return null;
  } catch {
    return null;
  }
}

interface PresetStyle {
  outerBg: string;
  cardBorder: string;
  headerBand?: string;
  eyebrowColor: string;
  ctaBg: string;
}

const PRESET_STYLES: Record<EmailPresetId, PresetStyle> = {
  standard: {
    outerBg: "#f8fafc",
    cardBorder: "1px solid #e2e8f0",
    eyebrowColor: "#235c52",
    ctaBg: "#235c52",
  },
  announcement: {
    outerBg: "#f4f7f6",
    cardBorder: "1px solid #d7e3df",
    headerBand: "4px solid #235c52",
    eyebrowColor: "#1b4941",
    ctaBg: "#1b4941",
  },
  digest: {
    outerBg: "#fafaf9",
    cardBorder: "1px solid #e6e9e7",
    headerBand: "6px solid #34d399",
    eyebrowColor: "#235c52",
    ctaBg: "#235c52",
  },
};

function renderParagraphsHtml(body: string): string {
  const paragraphs = body
    .split(/\r?\n\s*\r?\n/)
    .map((block) => block.trim())
    .filter(Boolean);

  if (paragraphs.length === 0) return "";

  return paragraphs
    .map((block) => {
      const safeBlock = escapeTextPreservingLiquid(block).replace(
        /\r?\n/g,
        "<br />",
      );
      return `<p style="margin:0 0 16px;font-size:15px;line-height:1.7;color:#475569;overflow-wrap:anywhere;word-break:break-word">${safeBlock}</p>`;
    })
    .join("\n                ");
}

/**
 * Generates a complete, email-client-safe HTML document from structured visual
 * fields while preserving Liquid template tags and keeping `<body>` intact for
 * backend tracking injection.
 */
export function buildEmailHtmlFromVisual(
  draft: EmailVisualDraft,
  preset: EmailPresetId = "standard",
): string {
  const style = PRESET_STYLES[preset] ?? PRESET_STYLES.standard;
  const eyebrow = draft.eyebrow.trim();
  const heading = draft.heading.trim();
  const ctaLabel = draft.ctaLabel.trim();
  const safeCtaUrl = ctaLabel ? sanitizeEmailUrl(draft.ctaUrl) : null;
  const footerNote = draft.footerNote.trim();

  const eyebrowBlock = eyebrow
    ? `<p style="margin:0 0 10px;font-size:12px;letter-spacing:0.08em;text-transform:uppercase;color:${style.eyebrowColor};font-weight:700">${escapeTextPreservingLiquid(eyebrow)}</p>`
    : "";

  const headingBlock = heading
    ? `<h1 style="margin:0 0 18px;font-size:22px;line-height:1.35;color:#0f172a;font-weight:800;overflow-wrap:anywhere;word-break:break-word">${escapeTextPreservingLiquid(heading)}</h1>`
    : "";

  const bodyBlock = renderParagraphsHtml(draft.body);

  const ctaBlock =
    ctaLabel && safeCtaUrl
      ? `<div style="margin:24px 0 8px"><a href="${escapeTextPreservingLiquid(safeCtaUrl)}" style="display:inline-block;padding:12px 22px;border-radius:10px;background:${style.ctaBg};color:#ffffff;text-decoration:none;font-size:14px;font-weight:700">${escapeTextPreservingLiquid(ctaLabel)}</a></div>`
      : "";

  const footerBlock = footerNote
    ? `<p style="margin:24px 0 0;padding-top:16px;border-top:1px solid #e2e8f0;font-size:12px;line-height:1.6;color:#64748b;overflow-wrap:anywhere;word-break:break-word">${escapeTextPreservingLiquid(footerNote)}</p>`
    : "";

  const cardTopRule = style.headerBand ? `border-top:${style.headerBand};` : "";

  return `<!doctype html>
<html lang="vi">
  <body style="margin:0;background:${style.outerBg};font-family:Arial,Helvetica,sans-serif;color:#0f172a">
    <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="padding:24px 12px">
      <tr>
        <td align="center">
          <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width:600px;width:100%;table-layout:fixed;background:#ffffff;border:${style.cardBorder};${cardTopRule}border-radius:16px;padding:24px">
            <tr>
              <td style="overflow-wrap:anywhere;word-break:break-word">
                ${eyebrowBlock}
                ${headingBlock}
                ${bodyBlock}
                ${ctaBlock}
                ${footerBlock}
              </td>
            </tr>
          </table>
        </td>
      </tr>
    </table>
  </body>
</html>`;
}

export function recipientKey(address: string, channel: BroadcastChannel): string {
  const trimmed = address.trim();
  return channel === "email" ? trimmed.toLowerCase() : trimmed;
}

export function normalizeRecipients(
  values: readonly string[],
  channel: BroadcastChannel,
): string[] {
  const recipients = new Map<string, string>();
  for (const value of values) {
    const address = value.trim();
    if (!address) continue;
    const key = recipientKey(address, channel);
    if (!recipients.has(key)) recipients.set(key, address);
  }
  return [...recipients.values()];
}

export function telegramMessageLength(subject: string, content: string): number {
  return subject.trim().length + content.trim().length + 2;
}

export function isValidRecipientAddress(
  address: string,
  channel: BroadcastChannel,
): boolean {
  const trimmed = address.trim();
  if (!trimmed) return false;
  if (channel === "telegram") {
    return TELEGRAM_USER_ID_PATTERN.test(trimmed) && trimmed !== "0";
  }
  return EMAIL_PATTERN.test(trimmed);
}

export function isLiquidTemplateError(message: string): boolean {
  return /^invalid liquid\b/i.test(message.trim());
}

export function isComposerLocked(hasJob: boolean, creating: boolean): boolean {
  return hasJob || creating;
}

export function shouldBlockDrawerBulkActions(
  isValidating: boolean,
  searchInput: string,
  debouncedSearch: string,
): boolean {
  return isValidating || searchInput.trim() !== debouncedSearch;
}

export function syncPostSubmitPaneState(
  nextView: "monitor" | "preview",
  currentMobilePane: "compose" | "preview" | "monitor",
  _currentRightPaneView: "monitor" | "preview",
): {
  rightPaneView: "monitor" | "preview";
  mobilePane: "compose" | "preview" | "monitor";
} {
  void _currentRightPaneView;
  return {
    rightPaneView: nextView,
    mobilePane: currentMobilePane === "compose" ? "compose" : nextView,
  };
}

export function resolvePreviewRecipient(
  channel: BroadcastChannel,
  selectedRecipients: readonly string[],
  knownRecipients: Record<string, KnownRecipient>,
  preferredAddress: string | undefined,
  locale: Locale,
): { address: string; displayName: string; isSample: boolean } {
  const validPreferred =
    preferredAddress &&
    isValidRecipientAddress(preferredAddress, channel) &&
    selectedRecipients.some(
      (item) => recipientKey(item, channel) === recipientKey(preferredAddress, channel),
    )
      ? preferredAddress.trim()
      : undefined;

  const candidate =
    validPreferred ??
    selectedRecipients.find((item) => isValidRecipientAddress(item, channel));

  if (candidate?.trim()) {
    const trimmed = candidate.trim();
    const known = knownRecipients[recipientKey(trimmed, channel)];
    return {
      address: trimmed,
      displayName: known?.displayName || trimmed,
      isSample: false,
    };
  }

  return {
    address: channel === "telegram" ? "100000001" : "reader@example.com",
    displayName: locale === "en" ? "Sample reader" : "Bạn đọc mẫu",
    isSample: true,
  };
}

export function hasUnsavedComposerChanges(input: {
  channel: BroadcastChannel;
  subject: string;
  content: string;
  visualDraft: EmailVisualDraft;
  emailMode: "visual" | "html";
  htmlCustomized: boolean;
  recipientCount: number;
}): boolean {
  if (input.recipientCount > 0) return true;

  if (input.channel === "telegram") {
    return (
      input.subject !== INITIAL_TELEGRAM_SUBJECT ||
      input.content !== INITIAL_TELEGRAM_CONTENT
    );
  }

  if (input.subject !== INITIAL_EMAIL_SUBJECT) return true;
  if (input.emailMode === "html" && input.htmlCustomized) return true;

  return (
    input.visualDraft.eyebrow !== INITIAL_EMAIL_VISUAL_DRAFT.eyebrow ||
    input.visualDraft.heading !== INITIAL_EMAIL_VISUAL_DRAFT.heading ||
    input.visualDraft.body !== INITIAL_EMAIL_VISUAL_DRAFT.body ||
    input.visualDraft.ctaLabel !== INITIAL_EMAIL_VISUAL_DRAFT.ctaLabel ||
    input.visualDraft.ctaUrl !== INITIAL_EMAIL_VISUAL_DRAFT.ctaUrl ||
    input.visualDraft.footerNote !== INITIAL_EMAIL_VISUAL_DRAFT.footerNote
  );
}

export function insertAtCursor(
  text: string,
  snippet: string,
  selectionStart?: number | null,
  selectionEnd?: number | null,
): { nextValue: string; nextCaret: number } {
  if (
    typeof selectionStart === "number" &&
    selectionStart >= 0 &&
    selectionStart <= text.length
  ) {
    const end =
      typeof selectionEnd === "number" && selectionEnd >= selectionStart
        ? Math.min(selectionEnd, text.length)
        : selectionStart;
    const nextValue = text.slice(0, selectionStart) + snippet + text.slice(end);
    return {
      nextValue,
      nextCaret: selectionStart + snippet.length,
    };
  }

  const needsSpace = text.length > 0 && !/\s$/.test(text);
  const inserted = (needsSpace ? " " : "") + snippet;
  const nextValue = text + inserted;
  return {
    nextValue,
    nextCaret: nextValue.length,
  };
}
