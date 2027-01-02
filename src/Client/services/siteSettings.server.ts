import { PUBLIC_SETTINGS_PATH, resolveSiteSettings, type SiteSettingValue } from "./siteSettings";

interface PublicSettingsEnvelope {
    data?: { settings?: unknown };
    hasError?: boolean;
}

export const PUBLIC_SETTINGS_TAG = "public-settings";
const PUBLIC_SETTINGS_REVALIDATE_SECONDS = 300;
const PUBLIC_SETTINGS_TIMEOUT_MS = 3_000;

function isSiteSettingValue(value: unknown): value is SiteSettingValue {
    if (!value || typeof value !== "object") return false;
    const setting = value as Record<string, unknown>;
    return typeof setting.key === "string" && (setting.value === undefined || typeof setting.value === "string");
}

export function getGatewayUrl() {
    const configuredUrl =
        process.env.GATEWAY_URL?.trim() ||
        process.env.NEXT_PUBLIC_GATEWAY_URL?.trim() ||
        "http://localhost:5000";
    return configuredUrl.replace(/\/+$/, "");
}

/** Returns undefined when the Gateway cannot be reached, so the browser asks again. */
export async function loadPublicSettings(): Promise<SiteSettingValue[] | undefined> {
    try {
        const response = await fetch(`${getGatewayUrl()}${PUBLIC_SETTINGS_PATH}`, {
            headers: { Accept: "application/json" },
            next: { revalidate: PUBLIC_SETTINGS_REVALIDATE_SECONDS, tags: [PUBLIC_SETTINGS_TAG] },
            signal: AbortSignal.timeout(PUBLIC_SETTINGS_TIMEOUT_MS),
        });
        if (!response.ok) return undefined;

        const payload = (await response.json()) as PublicSettingsEnvelope;
        if (payload.hasError || !Array.isArray(payload.data?.settings)) return undefined;
        return payload.data.settings.filter(isSiteSettingValue);
    } catch {
        return undefined;
    }
}

export async function loadPublicSiteSettings() {
    return resolveSiteSettings(await loadPublicSettings());
}
