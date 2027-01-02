import { ApiError, privateApi } from "../libs/api/base";
import { usePrivateApi } from "../libs/api/swr";
import type { ExportFormat, ExportJob } from "./exportJobs";

export const SHORT_LINKS_PATH = "/api/admin/short-links";
export const SHORT_LINK_CODE = /^[a-z0-9][a-z0-9-]{1,48}[a-z0-9]$/i;
export const SHORT_LINK_PASSWORD = { min: 6, max: 100 } as const;

export type ShortLinkTarget = "post" | "author" | "url";
export type ShortLinkStatus = "active" | "disabled" | "expired";

export interface ShortLink {
    id: number;
    code: string;
    shortUrl: string;
    targetType: ShortLinkTarget;
    targetId: number;
    targetLabel: string;
    targetUrl: string;
    targetAvailable: boolean;
    isShared: boolean;
    note: string;
    utmSource: string;
    utmMedium: string;
    utmCampaign: string;
    hasPassword: boolean;
    expiresAt: string;
    isActive: boolean;
    status: ShortLinkStatus;
    clickCount: number;
    lastClickedAt: string;
    createdByName: string;
    createdAt: string;
    updatedAt: string;
}

export interface ShortLinkFilters {
    search?: string;
    status?: ShortLinkStatus;
    targetType?: ShortLinkTarget;
    origin?: "admin" | "share";
    hasPassword?: boolean;
    sort?: "newest" | "clicks";
    after?: string;
    limit?: number;
}

/** What the editor holds. */
export interface ShortLinkFields {
    code?: string;
    targetType: ShortLinkTarget;
    targetId?: number;
    targetUrl?: string;
    note?: string;
    utmSource?: string;
    utmMedium?: string;
    utmCampaign?: string;
    passwordMode: "keep" | "set" | "remove";
    password?: string;
    expiresAt?: string;
    isActive: boolean;
}

export interface ShortLinkStats {
    link: ShortLink;
    days: number;
    periodClicks: number;
    activity: { date: string; clicks: number }[];
    sources: { name: string; clicks: number }[];
    devices: { name: string; clicks: number }[];
}

// The API leaves out fields that are empty, zero or false.
const EMPTY_LINK: ShortLink = {
    id: 0, code: "", shortUrl: "", targetType: "url", targetId: 0, targetLabel: "", targetUrl: "", targetAvailable: false,
    isShared: false, note: "", utmSource: "", utmMedium: "", utmCampaign: "", hasPassword: false, expiresAt: "",
    isActive: false, status: "active", clickCount: 0, lastClickedAt: "", createdByName: "", createdAt: "", updatedAt: "",
};
const complete = (link?: Partial<ShortLink>): ShortLink => ({ ...EMPTY_LINK, ...link });
const completeShares = (shares?: { name: string; clicks?: number }[]) =>
    (shares ?? []).map((share) => ({ ...share, clicks: share.clicks ?? 0 }));

/** Reduces a pasted address to what the server can find. Its query goes, because the Gateway may reject it. */
export function normalizeShortLinkSearch(input: string) {
    const text = input.trim();
    const address = /^([^\s?#]*[./][^\s?#]*)[?#]/.exec(text)?.[1] ?? text;
    const [, name, author] = /^(?:(?:https?:\/\/)?[^/\s]+)?(?:\/(?:s|posts)\/([^/\s]+)|(\/authors\/[^/\s]+))\/?$/i.exec(address) ?? [];
    return name ?? author ?? address.replace(/=/g, " ").trim();
}

export function shortLinksPath(filters: ShortLinkFilters) {
    const query = new URLSearchParams();
    for (const [key, value] of Object.entries(filters))
        if (value !== undefined && value !== "") query.set(key, String(value));
    return `${SHORT_LINKS_PATH}?${query}`;
}

/** Address to hand out. The server only knows it when the public address of the site is configured. */
export function shortLinkAddress(link: Pick<ShortLink, "code" | "shortUrl">) {
    return /^https?:/i.test(link.shortUrl) ? link.shortUrl : `${window.location.origin}/s/${link.code}`;
}

function webAddress(input = "") {
    const address = input.trim();
    return !address || /^[a-z][a-z0-9+.-]*:\/\//i.test(address) ? address : `https://${address}`;
}

const target = (fields: ShortLinkFields) => fields.targetType === "url"
    ? { targetType: fields.targetType, targetUrl: webAddress(fields.targetUrl) }
    : { targetType: fields.targetType, targetId: fields.targetId ?? 0 };

export function newShortLink(fields: ShortLinkFields) {
    return {
        code: fields.code?.trim() ?? "",
        targetUrl: "",
        ...target(fields),
        note: fields.note?.trim() ?? "",
        utmSource: fields.utmSource?.trim() ?? "",
        utmMedium: fields.utmMedium?.trim() ?? "",
        utmCampaign: fields.utmCampaign?.trim() ?? "",
        password: fields.passwordMode === "set" ? fields.password ?? "" : "",
        expiresAt: fields.expiresAt ?? "",
        isActive: fields.isActive,
    };
}

/** Only what differs, so that saving does not undo what somebody else changed in the meantime. */
export function shortLinkChanges(link: ShortLink, fields: ShortLinkFields) {
    const changes: Record<string, string | number | boolean> = {};
    const compare = (key: "note" | "utmSource" | "utmMedium" | "utmCampaign") => {
        const value = fields[key]?.trim() ?? "";
        if (value !== link[key]) changes[key] = value;
    };

    compare("note");
    if (fields.isActive !== link.isActive) changes.isActive = fields.isActive;
    if (link.isShared) return changes;

    compare("utmSource");
    compare("utmMedium");
    compare("utmCampaign");
    const sameTarget = fields.targetType === link.targetType && (fields.targetType === "url"
        ? webAddress(fields.targetUrl) === link.targetUrl
        : fields.targetId === link.targetId);
    if (!sameTarget) Object.assign(changes, target(fields));
    if (fields.passwordMode === "set") changes.password = fields.password ?? "";
    if (fields.passwordMode === "remove" && link.hasPassword) changes.password = "";
    const time = (value?: string) => (value ? Date.parse(value) : 0);
    if (time(fields.expiresAt) !== time(link.expiresAt)) changes.expiresAt = fields.expiresAt ?? "";
    return changes;
}

/** The field a refusal is about. The Gateway only passes on the message. */
export function shortLinkProblem(error: unknown): "code" | "targetUrl" | "targetId" | "expiresAt" | null {
    if (!(error instanceof ApiError)) return null;
    if (error.status === 409) return "code";
    if (error.status !== 400) return null;
    if (/web address/i.test(error.message)) return "targetUrl";
    if (/published post|existing author/i.test(error.message)) return "targetId";
    return /time in the future/i.test(error.message) ? "expiresAt" : null;
}

export function suggestPassword() {
    const alphabet = "23456789abcdefghjkmnpqrstuvwxyz";
    return Array.from(crypto.getRandomValues(new Uint32Array(10)), (value) => alphabet[value % alphabet.length]).join("");
}

export function useShortLinks(filters: ShortLinkFilters, enabled = true) {
    const query = usePrivateApi<{ links?: Partial<ShortLink>[]; after?: string }>(enabled && shortLinksPath(filters));
    return { ...query, links: query.data?.links?.map(complete) ?? [], after: query.data?.after };
}

export function useShortLinkStats(id: string, days: number, enabled = true) {
    const query = usePrivateApi<Partial<ShortLinkStats>>(
        enabled && /^\d+$/.test(id) && `${SHORT_LINKS_PATH}/${id}/stats?days=${days}`,
        { keepPreviousData: true },
    );
    const stats: ShortLinkStats | undefined = query.data && {
        link: complete(query.data.link),
        days: query.data.days ?? days,
        periodClicks: query.data.periodClicks ?? 0,
        activity: (query.data.activity ?? []).map((day) => ({ ...day, clicks: day.clicks ?? 0 })),
        sources: completeShares(query.data.sources),
        devices: completeShares(query.data.devices),
    };
    return { ...query, stats };
}

export async function createShortLink(fields: ShortLinkFields) {
    const { data } = await privateApi.post<{ link: Partial<ShortLink> }>(SHORT_LINKS_PATH, newShortLink(fields));
    return complete(data.link);
}

export async function updateShortLink(id: number, changes: ReturnType<typeof shortLinkChanges>) {
    const { data } = await privateApi.put<{ link: Partial<ShortLink> }>(`${SHORT_LINKS_PATH}/${id}`, changes);
    return complete(data.link);
}

export async function deleteShortLinks(ids: number[]) {
    const { data } = await privateApi.deleteWithBody<{ deletedCount?: number }>(`${SHORT_LINKS_PATH}/batch`, { ids });
    return data.deletedCount ?? 0;
}

export async function createShortLinkExport(filters: ShortLinkFilters, format: ExportFormat) {
    const { search, status, targetType, origin, hasPassword } = filters;
    const { data } = await privateApi.post<ExportJob>(`${SHORT_LINKS_PATH}/export/jobs`, {
        format, search, status, targetType, origin, hasPassword,
    });
    return data;
}
