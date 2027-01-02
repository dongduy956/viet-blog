import type { SettingItem, SiteSettingValue } from "@/services/siteSettings";

/** Form values by setting key, for example `{ "site.name": "App", "content.comments_enabled": true }`. */
export type SettingsFormValues = Record<string, string | number | boolean | null | undefined>;

export function settingsToForm(settings: readonly SettingItem[]): SettingsFormValues {
    return Object.fromEntries(settings.map(({ key, value = "", valueType }) => [
        key,
        valueType === "boolean" ? value.toLowerCase() === "true" : valueType === "number" ? Number(value) : value,
    ]));
}

/** Only what the person changed, so two people editing different settings do not overwrite each other. */
export function changedSettings(
    settings: readonly SettingItem[],
    values: SettingsFormValues,
): SiteSettingValue[] {
    const saved = settingsToForm(settings);
    const text = (value: SettingsFormValues[string]) => String(value ?? "").trim();
    return settings
        .filter(({ key }) => key in values && text(values[key]) !== text(saved[key]))
        .map(({ key }) => ({ key, value: text(values[key]) }));
}

export function isHttpUrl(value: unknown): value is string {
    return typeof value === "string" && /^https?:\/\//i.test(value.trim()) && URL.canParse(value.trim());
}
