import {
    DEFAULT_SITE_SETTINGS,
    resolveSiteSettings,
    type SiteSettings,
    type SiteSettingValue,
} from "./siteSettings";

interface PublicSettingsPayload {
    settings?: unknown;
}

interface PublicSettingsEnvelope {
    data?: PublicSettingsPayload;
    hasError?: boolean;
}

const PUBLIC_SETTINGS_REVALIDATE_SECONDS = 300;
const PUBLIC_SETTINGS_TIMEOUT_MS = 3_000;

function isSiteSettingValue(value: unknown): value is SiteSettingValue {
    if (!value || typeof value !== "object") return false;
    const setting = value as Record<string, unknown>;
    return typeof setting.key === "string" && typeof setting.value === "string";
}

function getGatewayUrl() {
    const configuredUrl =
        process.env.GATEWAY_URL?.trim() ||
        process.env.NEXT_PUBLIC_GATEWAY_URL?.trim() ||
        "http://localhost:5000";
    return configuredUrl.replace(/\/+$/, "");
}

export async function loadPublicSiteSettings(): Promise<SiteSettings> {
    try {
        const response = await fetch(`${getGatewayUrl()}/api/settings/public`, {
            headers: { Accept: "application/json" },
            next: { revalidate: PUBLIC_SETTINGS_REVALIDATE_SECONDS },
            signal: AbortSignal.timeout(PUBLIC_SETTINGS_TIMEOUT_MS),
        });
        if (!response.ok) return DEFAULT_SITE_SETTINGS;

        const payload = (await response.json()) as PublicSettingsEnvelope;
        if (payload.hasError || !Array.isArray(payload.data?.settings)) {
            return DEFAULT_SITE_SETTINGS;
        }

        return resolveSiteSettings(payload.data.settings.filter(isSiteSettingValue));
    } catch {
        return DEFAULT_SITE_SETTINGS;
    }
}
