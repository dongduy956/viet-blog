import { afterEach, describe, expect, test } from "bun:test";
import {
  TELEGRAM_CONNECT_TOKEN_PATH,
  TELEGRAM_DISCONNECT_PATH,
  disconnectTelegram,
  generateTelegramConnectToken,
  normalizeNewsletterCatalog,
  normalizeTelegramAccount,
  normalizeTelegramCatalog,
} from "../../src/Client/services/notificationService";

const originalFetch = globalThis.fetch;

afterEach(() => {
  globalThis.fetch = originalFetch;
});

describe("notification service", () => {
  test("normalizes omitted and legacy subscriber catalog fields", () => {
    expect(normalizeNewsletterCatalog({})).toEqual({
      subscribers: [],
      before: null,
      after: null,
    });

    expect(normalizeNewsletterCatalog({
      Subscribers: [{
        Id: "7",
        Email: " reader@example.com ",
        IsActive: true,
        SubscribedAt: "2026-10-10T00:00:00Z",
      }],
      After: "next",
    })).toEqual({
      subscribers: [{
        id: 7,
        email: "reader@example.com",
        isActive: true,
        subscribedAt: "2026-10-10T00:00:00Z",
        unsubscribedAt: "",
        createdAt: "",
        updatedAt: "",
      }],
      before: null,
      after: "next",
    });
  });

  test("filters malformed Telegram subscribers before the UI builds options", () => {
    const catalog = normalizeTelegramCatalog({
      subscribers: [
        { id: 1, telegramUserId: "654321", isActive: true },
        { id: 2, telegramUserId: 0 },
      ],
    });

    expect(catalog.subscribers).toHaveLength(1);
    expect(catalog.subscribers[0]?.telegramUserId).toBe(654321);
  });

  test("treats an omitted Telegram account response as disconnected", () => {
    expect(normalizeTelegramAccount({})).toMatchObject({
      isConnected: false,
      isActive: false,
      telegramUserId: 0,
    });
  });

  test("creates and disconnects a Telegram account through the configured routes", async () => {
    const requests: Array<{ url: string; method?: string; body?: string }> = [];
    globalThis.fetch = (async (input, init) => {
      const url = String(input);
      requests.push({
        url,
        method: init?.method,
        body: typeof init?.body === "string" ? init.body : undefined,
      });
      if (url === TELEGRAM_CONNECT_TOKEN_PATH) {
        return Response.json({
          data: {
            Token: "connect-token",
            ExpiresAt: "2026-10-10T00:15:00Z",
            BotUsername: "app_bot",
            ConnectUrl: "https://t.me/app_bot?start=connect-token",
          },
          hasError: false,
          errors: [],
        });
      }
      return Response.json({
        data: { success: true },
        hasError: false,
        errors: [],
      });
    }) as typeof fetch;

    const challenge = await generateTelegramConnectToken();
    const disconnected = await disconnectTelegram();

    expect(challenge.connectUrl).toBe("https://t.me/app_bot?start=connect-token");
    expect(disconnected.success).toBe(true);
    expect(requests).toEqual([
      { url: TELEGRAM_CONNECT_TOKEN_PATH, method: "POST", body: "{}" },
      { url: TELEGRAM_DISCONNECT_PATH, method: "POST", body: "{}" },
    ]);
  });
});
