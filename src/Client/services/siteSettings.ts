export type SettingValueType = "string" | "number" | "boolean" | "json";

export interface SettingItem {
    key: string;
    /** The Gateway leaves this out when the value is empty. */
    value?: string;
    valueType: SettingValueType;
    description: string;
    isPublic: boolean;
    updatedAt: string;
    updatedBy: number;
    updatedByName?: string;
}

export type SiteSettingValue = Pick<SettingItem, "key" | "value">;

export const PUBLIC_SETTINGS_PATH = "/api/settings/public";

export const SOCIAL_NETWORKS = ["facebook", "instagram", "youtube", "tiktok", "linkedin"] as const;
export type SocialNetwork = (typeof SOCIAL_NETWORKS)[number];

export interface SiteSettings {
    siteName: string;
    tagline: string;
    description: string;
    logoUrl: string;
    faviconUrl: string;
    contactEmail: string;
    editorialEmail: string;
    securityEmail: string;
    socialLinks: { network: SocialNetwork; url: string }[];
    registrationEnabled: boolean;
    commentsEnabled: boolean;
    monthlyReadingGoal: number;
    defaultTitle: string;
    defaultDescription: string;
    googleClientId: string;
    commentApprovalRequired: boolean;
    shareImageUrl: string;
    indexingEnabled: boolean;
}

/**
 * Turns the stored settings into what the pages show. A key that is missing gets its default. A key that was saved empty
 * stays empty, or falls back to the closest setting that has a value (title to site name, editorial e-mail to contact e-mail).
 */
export function resolveSiteSettings(
    settings?: readonly SiteSettingValue[],
): SiteSettings {
    const values = new Map((settings ?? []).map((setting) => [setting.key, setting.value?.trim() ?? ""]));
    const text = (key: string, fallback = "") => values.get(key) ?? fallback;
    const enabled = (key: string) => text(key, "true").toLowerCase() !== "false";

    const siteName = text("site.name") || "App";
    const description = text("site.description", "Nền tảng blog chia sẻ tri thức, phong cách sống, sức khỏe và công nghệ.");
    const contactEmail = text("site.contact_email") || "support@app.local";
    const monthlyGoal = Number(values.get("reader.monthly_goal"));
    return {
        siteName,
        tagline: text("site.tagline", "Những câu chuyện đẹp cho một cuộc sống ý nghĩa"),
        description,
        logoUrl: text("site.logo_url"),
        faviconUrl: text("site.favicon_url"),
        contactEmail,
        editorialEmail: text("site.editorial_email") || contactEmail,
        securityEmail: text("site.security_email") || contactEmail,
        socialLinks: SOCIAL_NETWORKS
            .map((network) => ({ network, url: text(`social.${network}_url`) }))
            .filter((link) => link.url),
        registrationEnabled: enabled("content.registration_enabled"),
        commentsEnabled: enabled("content.comments_enabled"),
        monthlyReadingGoal: Number.isFinite(monthlyGoal) && monthlyGoal >= 1 ? Math.floor(monthlyGoal) : 24,
        defaultTitle: text("seo.default_title") || siteName,
        defaultDescription: text("seo.default_description") || description,
        shareImageUrl: text("seo.share_image_url"),
        indexingEnabled: enabled("seo.indexing_enabled"),
        googleClientId: text("auth.google_client_id"),
        commentApprovalRequired: text("content.comments_require_approval").toLowerCase() === "true",
    };
}

export const DEFAULT_SITE_SETTINGS: SiteSettings = resolveSiteSettings();
