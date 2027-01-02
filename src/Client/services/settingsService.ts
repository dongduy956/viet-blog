import useSWRMutation from "swr/mutation";
import { privateApi, usePrivateApi, usePublicApi } from "@/libs/api";
import { PUBLIC_SETTINGS_PATH, resolveSiteSettings, type SettingItem, type SiteSettingValue } from "./siteSettings";

export { DEFAULT_SITE_SETTINGS, resolveSiteSettings } from "./siteSettings";
export type {
    SettingItem,
    SettingValueType,
    SiteSettings,
    SocialNetwork,
} from "./siteSettings";

export interface SettingCatalog {
    settings: SettingItem[];
}

export function useSettings() {
    return usePrivateApi<SettingCatalog>("/api/settings");
}

export function useSiteSettings() {
    const query = usePublicApi<{ settings: SiteSettingValue[] }>(PUBLIC_SETTINGS_PATH, {
        shouldRetryOnError: false,
    });
    return { ...resolveSiteSettings(query.data?.settings), query };
}

/** The server knows the type and visibility of every setting of the site, so only the values are sent. */
export function useUpdateSettings() {
    return useSWRMutation<SettingCatalog, Error, string, SiteSettingValue[]>(
        "/api/settings",
        async (url, { arg: settings }) => {
            const response = await privateApi.put<SettingCatalog>(url, { settings });
            return response.data;
        },
    );
}
