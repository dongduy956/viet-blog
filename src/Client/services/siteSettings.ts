export type SettingValueType = "string" | "number" | "boolean" | "json";

export interface SettingItem {
    key: string;
    value: string;
    valueType: SettingValueType;
    description: string;
    isPublic: boolean;
    updatedAt: string;
    updatedBy: number;
}

export type SiteSettingValue = Pick<SettingItem, "key" | "value">;

export interface SiteSettings {
    siteName: string;
    tagline: string;
    description: string;
    contactEmail: string;
    editorialEmail: string;
    securityEmail: string;
    monthlyReadingGoal: number;
    defaultTitle: string;
    defaultDescription: string;
}

export const DEFAULT_SITE_SETTINGS: SiteSettings = {
    siteName: "App",
    tagline: "Những câu chuyện đẹp cho một cuộc sống ý nghĩa",
    description: "Nền tảng blog chia sẻ tri thức, phong cách sống, sức khỏe và công nghệ.",
    contactEmail: "support@app.local",
    editorialEmail: "editorial@app.local",
    securityEmail: "security@app.local",
    monthlyReadingGoal: 24,
    defaultTitle: "App",
    defaultDescription: "Khám phá bài viết mới từ cộng đồng App.",
};

export function resolveSiteSettings(
    settings?: readonly SiteSettingValue[],
): SiteSettings {
    const values = new Map((settings ?? []).map((setting) => [setting.key, setting.value]));
    const value = (key: string, fallback: string) => values.get(key)?.trim() || fallback;
    const monthlyGoal = Number(values.get("reader.monthly_goal"));
    return {
        siteName: value("site.name", DEFAULT_SITE_SETTINGS.siteName),
        tagline: value("site.tagline", DEFAULT_SITE_SETTINGS.tagline),
        description: value("site.description", DEFAULT_SITE_SETTINGS.description),
        contactEmail: value("site.contact_email", DEFAULT_SITE_SETTINGS.contactEmail),
        editorialEmail: value("site.editorial_email", DEFAULT_SITE_SETTINGS.editorialEmail),
        securityEmail: value("site.security_email", DEFAULT_SITE_SETTINGS.securityEmail),
        monthlyReadingGoal: Number.isFinite(monthlyGoal) && monthlyGoal >= 1
            ? Math.floor(monthlyGoal) : DEFAULT_SITE_SETTINGS.monthlyReadingGoal,
        defaultTitle: value("seo.default_title", DEFAULT_SITE_SETTINGS.defaultTitle),
        defaultDescription: value("seo.default_description", DEFAULT_SITE_SETTINGS.defaultDescription),
    };
}
