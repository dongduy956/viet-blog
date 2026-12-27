import useSWRMutation from "swr/mutation";
import { privateApi, usePrivateApi, usePublicApi } from "@/libs/api";
import { resolveSiteSettings, type SettingItem } from "./siteSettings";

export { DEFAULT_SITE_SETTINGS, resolveSiteSettings } from "./siteSettings";
export type {
    SettingItem,
    SettingValueType,
    SiteSettings,
} from "./siteSettings";

export interface SettingCatalog {
    settings: SettingItem[];
}

export type PublicSettingItem = Pick<
    SettingItem,
    "key" | "value" | "valueType" | "description" | "isPublic"
>;

export interface ListPublicSettingsResponse {
    settings: PublicSettingItem[];
}

export interface UpdateSettingItem {
    key: string;
    value: string;
    valueType: SettingItem["valueType"];
    description?: string;
    isPublic: boolean;
}

export function useSettings() {
    return usePrivateApi<SettingCatalog>("/api/settings");
}

export function usePublicSettings() {
    return usePublicApi<ListPublicSettingsResponse>("/api/settings/public", {
        shouldRetryOnError: false,
    });
}

export function useSiteSettings() {
    const query = usePublicSettings();
    return { ...resolveSiteSettings(query.data?.settings), query };
}

export function useUpdateSettings() {
    return useSWRMutation<
        SettingCatalog,
        Error,
        string,
        { settings: UpdateSettingItem[] }
    >("/api/settings", async (url, { arg }) => {
        const response = await privateApi.put<SettingCatalog>(
            url,
            arg as unknown as Record<string, unknown>,
        );
        return response.data;
    });
}
