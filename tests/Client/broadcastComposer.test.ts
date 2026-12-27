import { describe, expect, test } from "bun:test";
import {
  EMAIL_PATTERN,
  INITIAL_EMAIL_SUBJECT,
  INITIAL_EMAIL_VISUAL_DRAFT,
  INITIAL_TELEGRAM_CONTENT,
  INITIAL_TELEGRAM_SUBJECT,
  MAX_RECIPIENTS,
  TELEGRAM_MAX_MESSAGE_LENGTH,
  TELEGRAM_USER_ID_PATTERN,
  buildEmailHtmlFromVisual,
  escapeTextPreservingLiquid,
  hasUnsavedComposerChanges,
  insertAtCursor,
  isComposerLocked,
  isLiquidTemplateError,
  isValidRecipientAddress,
  normalizeRecipients,
  recipientKey,
  resolvePreviewRecipient,
  sanitizeEmailUrl,
  shouldBlockDrawerBulkActions,
  syncPostSubmitPaneState,
  telegramMessageLength,
  type EmailVisualDraft,
  type KnownRecipient,
} from "../../src/Client/components/admin/broadcast/emailTemplates";
import { getCommunicationHubTabs } from "../../src/Client/components/admin/CommunicationHubNav";

describe("broadcast composer pure helpers", () => {
  test("escapeTextPreservingLiquid escapes HTML outside Liquid tags while preserving tag syntax", () => {
    const input =
      'Hello <script>alert("xss")</script> & {% if recipient.count > 0 and recipient.name != "a" %}{{ recipient.displayName }}{% else %}friend{% endif %}!';
    const output = escapeTextPreservingLiquid(input);

    expect(output).toContain("&lt;script&gt;alert(&quot;xss&quot;)&lt;/script&gt; &amp;");
    expect(output).toContain('{% if recipient.count > 0 and recipient.name != "a" %}');
    expect(output).toContain("{{ recipient.displayName }}");
    expect(output).toContain("{% else %}");
    expect(output).toContain("{% endif %}");
  });

  test("sanitizeEmailUrl permits safe http(s), mailto, and Liquid tag URLs and rejects unsafe schemes", () => {
    expect(sanitizeEmailUrl("  https://vietblog.dev/posts/hello?a=1&b=2  ")).toBe(
      "https://vietblog.dev/posts/hello?a=1&b=2",
    );
    expect(sanitizeEmailUrl("http://localhost:3000/news")).toBe("http://localhost:3000/news");
    expect(sanitizeEmailUrl("mailto:hello@vietblog.dev")).toBe("mailto:hello@vietblog.dev");
    expect(sanitizeEmailUrl("{{ broadcast.url }}")).toBe("{{ broadcast.url }}");

    expect(sanitizeEmailUrl("")).toBeNull();
    expect(sanitizeEmailUrl("   ")).toBeNull();
    expect(sanitizeEmailUrl("javascript:alert(1)")).toBeNull();
    expect(sanitizeEmailUrl("JAVASCRIPT:alert(1)")).toBeNull();
    expect(sanitizeEmailUrl("data:text/html,<script>alert(1)</script>")).toBeNull();
    expect(sanitizeEmailUrl("ftp://example.com/file")).toBeNull();
  });

  test("buildEmailHtmlFromVisual generates complete HTML document for all presets with safe paragraphs and CTA", () => {
    const draft: EmailVisualDraft = {
      eyebrow: "BẢN TIN <MỚI>",
      heading: "Xin chào {% if recipient.displayName != empty %}{{ recipient.displayName }}{% else %}bạn{% endif %},",
      body: "Đoạn 1 có ký tự & đặc biệt.\nDòng 2 trong đoạn 1.\n\nĐoạn 2 dành cho {{ recipient.email }}.",
      ctaLabel: "Đọc ngay",
      ctaUrl: "https://example.com/post?id=1&ref=mail",
      footerNote: "Ghi chú cuối thư",
    };

    for (const preset of ["standard", "announcement", "digest"] as const) {
      const html = buildEmailHtmlFromVisual(draft, preset);
      expect(html).toContain("<!doctype html>");
      expect(html).toContain("<html");
      expect(html).toContain("<body");
      expect(html).toContain("</body>");
      expect(html).toContain("BẢN TIN &lt;MỚI&gt;");
      expect(html).toContain("{% if recipient.displayName != empty %}{{ recipient.displayName }}{% else %}bạn{% endif %}");
      expect(html).toContain("Đoạn 1 có ký tự &amp; đặc biệt.<br />Dòng 2 trong đoạn 1.");
      expect(html).toContain("Đoạn 2 dành cho {{ recipient.email }}.");
      expect(html).toContain('href="https://example.com/post?id=1&amp;ref=mail"');
      expect(html).toContain("Đọc ngay");
      expect(html).toContain("Ghi chú cuối thư");
      expect(html).toContain('width="100%"');
      expect(html).toContain("max-width:600px");
      expect(html).toContain("overflow-wrap:anywhere");
    }
  });

  test("buildEmailHtmlFromVisual omits CTA when label or URL is blank or unsafe, and omits blank footer/eyebrow", () => {
    const unsafeCtaDraft: EmailVisualDraft = {
      eyebrow: "   ",
      heading: "Chào bạn",
      body: "Nội dung chính",
      ctaLabel: "Bấm vào đây",
      ctaUrl: "javascript:alert(1)",
      footerNote: "",
    };

    const html = buildEmailHtmlFromVisual(unsafeCtaDraft, "standard");
    expect(html).not.toContain("Bấm vào đây");
    expect(html).not.toContain("javascript:");
    expect(html).not.toContain("<a ");

    const blankLabelDraft: EmailVisualDraft = {
      ...unsafeCtaDraft,
      ctaLabel: "   ",
      ctaUrl: "https://example.com",
    };
    expect(buildEmailHtmlFromVisual(blankLabelDraft, "standard")).not.toContain("https://example.com");
  });

  test("normalizeRecipients trims, skips blanks, and deduplicates according to channel rules", () => {
    expect(
      normalizeRecipients(
        ["  Reader@Example.com ", "reader@example.com", "", "   ", "second@example.com"],
        "email",
      ),
    ).toEqual(["Reader@Example.com", "second@example.com"]);

    expect(
      normalizeRecipients([" 12345 ", "12345", "67890", ""], "telegram"),
    ).toEqual(["12345", "67890"]);

    expect(recipientKey("User@Test.com", "email")).toBe("user@test.com");
    expect(recipientKey("12345", "telegram")).toBe("12345");
    expect(MAX_RECIPIENTS).toBe(500);
    expect(TELEGRAM_MAX_MESSAGE_LENGTH).toBe(4096);
    expect(EMAIL_PATTERN.test("valid@example.com")).toBe(true);
    expect(EMAIL_PATTERN.test("invalid-email")).toBe(false);
    expect(TELEGRAM_USER_ID_PATTERN.test("123456")).toBe(true);
    expect(TELEGRAM_USER_ID_PATTERN.test("abc")).toBe(false);
  });

  test("telegramMessageLength counts trimmed subject + trimmed content + separator", () => {
    expect(telegramMessageLength("  Hello  ", "  World  ")).toBe(12);
  });

  test("resolvePreviewRecipient prefers selected recipient and falls back cleanly to sample data", () => {
    const known: Record<string, KnownRecipient> = {
      "reader@vietblog.dev": {
        id: 11,
        displayName: "Minh Nguyen",
        label: "reader@vietblog.dev",
      },
      "999001": {
        id: 22,
        displayName: "Lan Tran",
        label: "Lan Tran · ID 999001",
      },
    };

    expect(
      resolvePreviewRecipient("email", ["reader@vietblog.dev", "other@vietblog.dev"], known, "other@vietblog.dev", "vi"),
    ).toEqual({
      address: "other@vietblog.dev",
      displayName: "other@vietblog.dev",
      isSample: false,
    });

    expect(
      resolvePreviewRecipient("email", ["reader@vietblog.dev"], known, undefined, "vi"),
    ).toEqual({
      address: "reader@vietblog.dev",
      displayName: "Minh Nguyen",
      isSample: false,
    });

    expect(resolvePreviewRecipient("email", [], known, undefined, "vi")).toEqual({
      address: "reader@example.com",
      displayName: "Bạn đọc mẫu",
      isSample: true,
    });

    expect(resolvePreviewRecipient("telegram", [], known, undefined, "en")).toEqual({
      address: "100000001",
      displayName: "Sample reader",
      isSample: true,
    });
  });

  test("hasUnsavedComposerChanges detects pristine defaults vs dirty edits across channels", () => {
    expect(
      hasUnsavedComposerChanges({
        channel: "email",
        subject: INITIAL_EMAIL_SUBJECT,
        content: buildEmailHtmlFromVisual(INITIAL_EMAIL_VISUAL_DRAFT, "standard"),
        visualDraft: INITIAL_EMAIL_VISUAL_DRAFT,
        emailMode: "visual",
        htmlCustomized: false,
        recipientCount: 0,
      }),
    ).toBe(false);

    expect(
      hasUnsavedComposerChanges({
        channel: "email",
        subject: INITIAL_EMAIL_SUBJECT,
        content: buildEmailHtmlFromVisual(INITIAL_EMAIL_VISUAL_DRAFT, "standard"),
        visualDraft: { ...INITIAL_EMAIL_VISUAL_DRAFT, heading: "Custom heading" },
        emailMode: "visual",
        htmlCustomized: false,
        recipientCount: 0,
      }),
    ).toBe(true);

    expect(
      hasUnsavedComposerChanges({
        channel: "email",
        subject: INITIAL_EMAIL_SUBJECT,
        content: "<p>Custom</p>",
        visualDraft: INITIAL_EMAIL_VISUAL_DRAFT,
        emailMode: "html",
        htmlCustomized: true,
        recipientCount: 0,
      }),
    ).toBe(true);

    expect(
      hasUnsavedComposerChanges({
        channel: "telegram",
        subject: INITIAL_TELEGRAM_SUBJECT,
        content: INITIAL_TELEGRAM_CONTENT,
        visualDraft: INITIAL_EMAIL_VISUAL_DRAFT,
        emailMode: "visual",
        htmlCustomized: false,
        recipientCount: 0,
      }),
    ).toBe(false);

    expect(
      hasUnsavedComposerChanges({
        channel: "telegram",
        subject: INITIAL_TELEGRAM_SUBJECT,
        content: INITIAL_TELEGRAM_CONTENT,
        visualDraft: INITIAL_EMAIL_VISUAL_DRAFT,
        emailMode: "visual",
        htmlCustomized: false,
        recipientCount: 1,
      }),
    ).toBe(true);
  });

  test("insertAtCursor inserts snippet at exact selection range and returns updated caret", () => {
    expect(insertAtCursor("Xin chào ,", "{{ recipient.displayName }}", 9, 9)).toEqual({
      nextValue: "Xin chào {{ recipient.displayName }},",
      nextCaret: 9 + "{{ recipient.displayName }}".length,
    });

    expect(insertAtCursor("Hello [name]!", "{{ recipient.email }}", 6, 12)).toEqual({
      nextValue: "Hello {{ recipient.email }}!",
      nextCaret: 6 + "{{ recipient.email }}".length,
    });

    expect(insertAtCursor("Hello", "{{ recipient.email }}")).toEqual({
      nextValue: "Hello {{ recipient.email }}",
      nextCaret: "Hello {{ recipient.email }}".length,
    });
  });

  test("syncPostSubmitPaneState keeps desktop monitor switcher from getting stuck after mobile preview", () => {
    const afterShowPreview = syncPostSubmitPaneState("preview", "monitor", "preview");
    expect(afterShowPreview).toEqual({
      rightPaneView: "preview",
      mobilePane: "preview",
    });

    const afterDesktopSwitchToMonitor = syncPostSubmitPaneState(
      "monitor",
      afterShowPreview.mobilePane,
      afterShowPreview.rightPaneView,
    );
    expect(afterDesktopSwitchToMonitor).toEqual({
      rightPaneView: "monitor",
      mobilePane: "monitor",
    });

    const whileComposingOnMobile = syncPostSubmitPaneState("preview", "compose", "monitor");
    expect(whileComposingOnMobile).toEqual({
      rightPaneView: "preview",
      mobilePane: "compose",
    });
  });

  test("isComposerLocked locks composer controls while submission is in flight or job exists", () => {
    expect(isComposerLocked(false, false)).toBe(false);
    expect(isComposerLocked(false, true)).toBe(true);
    expect(isComposerLocked(true, false)).toBe(true);
    expect(isComposerLocked(true, true)).toBe(true);
  });

  test("resolvePreviewRecipient ignores invalid recipient typos and falls back to valid entry or sample", () => {
    const known: Record<string, KnownRecipient> = {};

    expect(isValidRecipientAddress("bad-email", "email")).toBe(false);
    expect(isValidRecipientAddress("0", "telegram")).toBe(false);
    expect(isValidRecipientAddress("987654", "telegram")).toBe(true);

    expect(
      resolvePreviewRecipient("email", ["not-an-email"], known, "not-an-email", "vi"),
    ).toEqual({
      address: "reader@example.com",
      displayName: "Bạn đọc mẫu",
      isSample: true,
    });

    expect(
      resolvePreviewRecipient(
        "email",
        ["not-an-email", "valid@vietblog.dev"],
        known,
        "not-an-email",
        "vi",
      ),
    ).toEqual({
      address: "valid@vietblog.dev",
      displayName: "valid@vietblog.dev",
      isSample: false,
    });

    expect(
      resolvePreviewRecipient("telegram", ["abc"], known, "abc", "en"),
    ).toEqual({
      address: "100000001",
      displayName: "Sample reader",
      isSample: true,
    });
  });

  test("isLiquidTemplateError distinguishes Liquid compile errors from generic or recipient errors", () => {
    expect(isLiquidTemplateError("Invalid Liquid subject: Expected end of tag")).toBe(true);
    expect(isLiquidTemplateError("Invalid Liquid content: Syntax error")).toBe(true);
    expect(isLiquidTemplateError("Invalid preview recipient address.")).toBe(false);
    expect(isLiquidTemplateError("Network timeout")).toBe(false);
  });

  test("shouldBlockDrawerBulkActions blocks bulk selection while query is validating or search debounce pending", () => {
    expect(shouldBlockDrawerBulkActions(false, "minh", "minh")).toBe(false);
    expect(shouldBlockDrawerBulkActions(false, " minh ", "minh")).toBe(false);
    expect(shouldBlockDrawerBulkActions(true, "minh", "minh")).toBe(true);
    expect(shouldBlockDrawerBulkActions(false, "lan", "minh")).toBe(true);
  });

  test("getCommunicationHubTabs omits subscriber and broadcast history links without notifications:read", () => {
    expect(getCommunicationHubTabs(false, "vi")).toEqual([]);
    expect(getCommunicationHubTabs(true, "en").map((tab) => tab.key)).toEqual([
      "newsletter",
      "telegram",
      "broadcasts",
    ]);
  });
});
