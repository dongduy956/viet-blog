import type {
    BatchDeletionResult,
    GenerateConnectTokenResponse,
    GetTelegramAccountResponse,
    NewsletterActionResult,
    NewsletterSubscriptionResult,
    SubscriberCatalog,
    SubscriberParams,
    SubscriberProfile,
    TelegramActionResult,
    TelegramAccountSummary,
    TelegramConnectToken,
    TelegramSubscriberCatalog,
    TelegramSubscriberProfile,
} from "@/libs/api";
import { privateApi, publicApi, usePrivateApi } from "@/libs/api";
import type { SWRConfiguration } from "swr";
import useSWRMutation from "swr/mutation";

export const NEWSLETTER_SUBSCRIPTIONS_PATH =
    "/api/notifications/newsletter/subscriptions";
export const TELEGRAM_SUBSCRIPTIONS_PATH =
    "/api/notifications/telegram/subscriptions";
export const TELEGRAM_CONNECT_TOKEN_PATH =
    "/api/notifications/telegram/connect-token";
export const TELEGRAM_ACCOUNT_PATH =
    "/api/notifications/telegram/account";
export const TELEGRAM_DISCONNECT_PATH =
    "/api/notifications/telegram/disconnect";

type ApiRecord = Record<string, unknown>;

function asRecord(value: unknown): ApiRecord {
    return value && typeof value === "object" ? value as ApiRecord : {};
}

function readValue(source: ApiRecord, camelCase: string, pascalCase: string) {
    return source[camelCase] ?? source[pascalCase];
}

function readString(source: ApiRecord, camelCase: string, pascalCase: string) {
    const value = readValue(source, camelCase, pascalCase);
    return typeof value === "string" ? value : "";
}

function readNumber(source: ApiRecord, camelCase: string, pascalCase: string) {
    const value = readValue(source, camelCase, pascalCase);
    if (typeof value === "number" && Number.isFinite(value)) return value;
    if (typeof value === "string" && /^-?\d+$/.test(value)) {
        const parsed = Number(value);
        if (Number.isSafeInteger(parsed)) return parsed;
    }
    return 0;
}

function readBoolean(source: ApiRecord, camelCase: string, pascalCase: string) {
    const value = readValue(source, camelCase, pascalCase);
    return value === true || value === "true";
}

function readItems(source: ApiRecord) {
    const value = readValue(source, "subscribers", "Subscribers");
    return Array.isArray(value) ? value : [];
}

export function normalizeNewsletterCatalog(value: unknown): SubscriberCatalog {
    const source = asRecord(value);
    const subscribers = readItems(source).flatMap((item): SubscriberProfile[] => {
        const subscriber = asRecord(item);
        const email = readString(subscriber, "email", "Email").trim();
        if (!email) return [];
        return [{
            id: readNumber(subscriber, "id", "Id"),
            email,
            isActive: readBoolean(subscriber, "isActive", "IsActive"),
            subscribedAt: readString(subscriber, "subscribedAt", "SubscribedAt"),
            unsubscribedAt: readString(subscriber, "unsubscribedAt", "UnsubscribedAt"),
            createdAt: readString(subscriber, "createdAt", "CreatedAt"),
            updatedAt: readString(subscriber, "updatedAt", "UpdatedAt"),
        }];
    });

    return {
        subscribers,
        before: readString(source, "before", "Before") || null,
        after: readString(source, "after", "After") || null,
    };
}

export function normalizeTelegramCatalog(value: unknown): TelegramSubscriberCatalog {
    const source = asRecord(value);
    const subscribers = readItems(source).flatMap((item): TelegramSubscriberProfile[] => {
        const subscriber = asRecord(item);
        const telegramUserId = readNumber(subscriber, "telegramUserId", "TelegramUserId");
        if (telegramUserId <= 0) return [];
        return [{
            id: readNumber(subscriber, "id", "Id"),
            userId: readNumber(subscriber, "userId", "UserId"),
            telegramUserId,
            telegramUsername: readString(subscriber, "telegramUsername", "TelegramUsername"),
            firstName: readString(subscriber, "firstName", "FirstName"),
            lastName: readString(subscriber, "lastName", "LastName"),
            languageCode: readString(subscriber, "languageCode", "LanguageCode"),
            isActive: readBoolean(subscriber, "isActive", "IsActive"),
            subscribedAt: readString(subscriber, "subscribedAt", "SubscribedAt"),
            unsubscribedAt: readString(subscriber, "unsubscribedAt", "UnsubscribedAt"),
            createdAt: readString(subscriber, "createdAt", "CreatedAt"),
            updatedAt: readString(subscriber, "updatedAt", "UpdatedAt"),
        }];
    });

    return {
        subscribers,
        before: readString(source, "before", "Before") || null,
        after: readString(source, "after", "After") || null,
    };
}

export function normalizeTelegramAccount(value: unknown): TelegramAccountSummary {
    const source = asRecord(value);
    return {
        isConnected: readBoolean(source, "isConnected", "IsConnected"),
        isActive: readBoolean(source, "isActive", "IsActive"),
        telegramUserId: readNumber(source, "telegramUserId", "TelegramUserId"),
        telegramUsername: readString(source, "telegramUsername", "TelegramUsername"),
        firstName: readString(source, "firstName", "FirstName"),
        connectedAt: readString(source, "connectedAt", "ConnectedAt"),
        subscribedAt: readString(source, "subscribedAt", "SubscribedAt"),
        unsubscribedAt: readString(source, "unsubscribedAt", "UnsubscribedAt"),
    };
}

export function normalizeTelegramConnectToken(value: unknown): TelegramConnectToken {
    const source = asRecord(value);
    return {
        token: readString(source, "token", "Token"),
        expiresAt: readString(source, "expiresAt", "ExpiresAt"),
        botUsername: readString(source, "botUsername", "BotUsername"),
        connectUrl: readString(source, "connectUrl", "ConnectUrl"),
    };
}

export async function subscribeNewsletter(
    email: string,
): Promise<NewsletterSubscriptionResult> {
    const response = await publicApi.post<NewsletterSubscriptionResult>(
        NEWSLETTER_SUBSCRIPTIONS_PATH,
        { email },
    );

    return response.data;
}

/** The link in a newsletter mail works without signing in. */
export async function openNewsletterLink(action: "confirm" | "unsubscribe", token: string) {
    const response = await publicApi.post<{ success: boolean; email?: string }>(`/api/newsletter/${action}`, { token });
    return response.data.email ?? "";
}

export async function unsubscribeMyNewsletter() {
    await privateApi.delete("/api/newsletter/me");
}

function subscriptionsKey(params: SubscriberParams) {
    const query = new URLSearchParams();
    if (params.before) query.set("before", params.before);
    if (params.after) query.set("after", params.after);
    if (params.limit != null) query.set("limit", String(params.limit));
    if (params.search) query.set("search", params.search);
    if (params.isActive != null) query.set("isActive", String(params.isActive));
    if (params.subscribedAtFrom) {
        query.set("subscribedAtFrom", params.subscribedAtFrom);
    }
    if (params.subscribedAtTo) {
        query.set("subscribedAtTo", params.subscribedAtTo);
    }

    const queryString = query.toString();
    return queryString
        ? `${NEWSLETTER_SUBSCRIPTIONS_PATH}?${queryString}`
        : NEWSLETTER_SUBSCRIPTIONS_PATH;
}

export function useNewsletterSubscriptions(
    params: SubscriberParams,
    swrConfig?: SWRConfiguration<SubscriberCatalog>,
    enabled = true,
) {
    const response = usePrivateApi<SubscriberCatalog>(
        enabled ? subscriptionsKey(params) : null,
        swrConfig,
    );
    return {
        ...response,
        data: response.data ? normalizeNewsletterCatalog(response.data) : undefined,
    };
}

export function useDeactivateNewsletterSubscription() {
    return useSWRMutation<NewsletterActionResult, Error, string, number>(
        NEWSLETTER_SUBSCRIPTIONS_PATH,
        async (_url, { arg: id }) => {
            const response = await privateApi.patch<NewsletterActionResult>(
                `${NEWSLETTER_SUBSCRIPTIONS_PATH}/${id}/deactivate`,
                {},
            );
            return response.data;
        },
    );
}

export function useDeleteNewsletterSubscription() {
    return useSWRMutation<NewsletterActionResult, Error, string, number>(
        NEWSLETTER_SUBSCRIPTIONS_PATH,
        async (_url, { arg: id }) => {
            const response = await privateApi.delete<NewsletterActionResult>(
                `${NEWSLETTER_SUBSCRIPTIONS_PATH}/${id}`,
            );
            return response.data;
        },
    );
}

export function useDeleteManyNewsletterSubscriptions() {
    return useSWRMutation<BatchDeletionResult, Error, string, number[]>(
        `${NEWSLETTER_SUBSCRIPTIONS_PATH}/batch`,
        async (url, { arg: ids }) => {
            const response = await privateApi.deleteWithBody<
                BatchDeletionResult,
                { ids: number[] }
            >(url, { ids });
            return response.data;
        },
    );
}

export function useTelegramSubscriptions(
    params: SubscriberParams,
    swrConfig?: SWRConfiguration<TelegramSubscriberCatalog>,
    enabled = true,
) {
    const response = usePrivateApi<TelegramSubscriberCatalog>(
        enabled ? telegramSubscriptionsKey(params) : null,
        swrConfig,
    );
    return {
        ...response,
        data: response.data ? normalizeTelegramCatalog(response.data) : undefined,
    };
}

export function useTelegramAccount(
    swrConfig?: SWRConfiguration<GetTelegramAccountResponse>,
    enabled = true,
) {
    const response = usePrivateApi<GetTelegramAccountResponse>(
        enabled ? TELEGRAM_ACCOUNT_PATH : null,
        swrConfig,
    );
    return {
        ...response,
        data: response.data ? normalizeTelegramAccount(response.data) : undefined,
    };
}

export async function generateTelegramConnectToken(): Promise<TelegramConnectToken> {
    const response = await privateApi.post<GenerateConnectTokenResponse>(
        TELEGRAM_CONNECT_TOKEN_PATH,
        {},
    );
    return normalizeTelegramConnectToken(response.data);
}

export async function disconnectTelegram(): Promise<TelegramActionResult> {
    const response = await privateApi.post<TelegramActionResult>(
        TELEGRAM_DISCONNECT_PATH,
        {},
    );
    return response.data;
}

export function useDeactivateTelegramSubscription() {
    return useSWRMutation<TelegramActionResult, Error, string, number>(
        TELEGRAM_SUBSCRIPTIONS_PATH,
        async (_url, { arg: id }) => {
            const response = await privateApi.patch<TelegramActionResult>(
                `${TELEGRAM_SUBSCRIPTIONS_PATH}/${id}/deactivate`,
                {},
            );
            return response.data;
        },
    );
}

export function useDeleteTelegramSubscription() {
    return useSWRMutation<TelegramActionResult, Error, string, number>(
        TELEGRAM_SUBSCRIPTIONS_PATH,
        async (_url, { arg: id }) => {
            const response = await privateApi.delete<TelegramActionResult>(
                `${TELEGRAM_SUBSCRIPTIONS_PATH}/${id}`,
            );
            return response.data;
        },
    );
}

export function useDeleteManyTelegramSubscriptions() {
    return useSWRMutation<BatchDeletionResult, Error, string, number[]>(
        `${TELEGRAM_SUBSCRIPTIONS_PATH}/batch`,
        async (url, { arg: ids }) => {
            const response = await privateApi.deleteWithBody<
                BatchDeletionResult,
                { ids: number[] }
            >(url, { ids });
            return response.data;
        },
    );
}

function telegramSubscriptionsKey(params: SubscriberParams) {
    const query = new URLSearchParams();
    if (params.before) query.set("before", params.before);
    if (params.after) query.set("after", params.after);
    if (params.limit != null) query.set("limit", String(params.limit));
    if (params.search) query.set("search", params.search);
    if (params.isActive != null) query.set("isActive", String(params.isActive));
    if (params.subscribedAtFrom) {
        query.set("subscribedAtFrom", params.subscribedAtFrom);
    }
    if (params.subscribedAtTo) {
        query.set("subscribedAtTo", params.subscribedAtTo);
    }

    const queryString = query.toString();
    return queryString
        ? `${TELEGRAM_SUBSCRIPTIONS_PATH}?${queryString}`
        : TELEGRAM_SUBSCRIPTIONS_PATH;
}
