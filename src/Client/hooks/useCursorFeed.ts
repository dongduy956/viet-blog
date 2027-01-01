"use client";

import { useCallback, useEffect, useMemo } from "react";
import useSWRInfinite from "swr/infinite";
import { privateApi, publicApi, tokenStorage } from "@/libs/api";
import { normalizeApiData } from "@/libs/api/normalize";

const FEEDS_CHANGED_EVENT = "app:feeds-changed";

/** Loads every list on the page again. SWR skips paged lists when it refreshes by filter. */
export function refreshCursorFeeds() {
    window.dispatchEvent(new Event(FEEDS_CHANGED_EVENT));
}

export interface CursorRequest {
    before?: string;
    after?: string;
    limit?: number;
}

interface CursorResponse {
    before?: string | null;
    after?: string | null;
}

export function cursorQuery(params?: object) {
    const query = new URLSearchParams();
    for (const [key, value] of Object.entries(params ?? {}).sort(([left], [right]) => left.localeCompare(right))) {
        if (value !== undefined && value !== null && value !== "" && (!Array.isArray(value) || value.length > 0))
            query.set(key, Array.isArray(value) ? value.join(",") : String(value));
    }
    return query;
}

export function useCursorFeed<Response extends CursorResponse, Item extends { id: number }>(
    path: string,
    params: object | undefined,
    itemsKey: keyof Response,
    enabled = true,
    authenticated = false,
) {
    const queryString = cursorQuery(params).toString();
    const sessionKey = authenticated ? tokenStorage.getAccessToken() ?? "" : "public";
    const { data: pages, error, isValidating, size, setSize, mutate } = useSWRInfinite<Response>(
        (pageIndex, previousPage: Response | null) => {
            if (!enabled || !sessionKey || (pageIndex > 0 && !previousPage?.after)) return null;
            const query = new URLSearchParams(queryString);
            if (pageIndex > 0 && previousPage?.after) {
                query.delete("before");
                query.set("after", previousPage.after);
            }
            return [`${path}?${query}`, sessionKey] as const;
        },
        async ([url]: readonly [string, string]) => {
            const response = await (authenticated ? privateApi : publicApi).get<Response>(url);
            return normalizeApiData(response.data);
        },
        { revalidateFirstPage: authenticated, revalidateOnFocus: authenticated, revalidateAll: authenticated, persistSize: false, shouldRetryOnError: false },
    );
    useEffect(() => {
        const refresh = () => void mutate().catch(() => undefined);
        window.addEventListener(FEEDS_CHANGED_EVENT, refresh);
        return () => window.removeEventListener(FEEDS_CHANGED_EVENT, refresh);
    }, [mutate]);
    const data = useMemo(() => {
        if (!enabled || !pages?.length) return undefined;
        const items = pages.flatMap(page => (Array.isArray(page?.[itemsKey]) ? (page[itemsKey] as Item[]) : []));
        const uniqueItems = Array.from(new Map(items.filter((item): item is Item => Boolean(item && typeof item === "object" && "id" in item)).map(item => [item.id, item])).values());
        return { ...pages[0], [itemsKey]: uniqueItems, after: pages.at(-1)?.after } as Response;
    }, [enabled, pages, itemsKey]);
    const hasMore = Boolean(enabled && pages?.at(-1)?.after);
    const isLoading = enabled && !pages && !error;
    const isLoadingMore = Boolean(enabled && !error && pages && (isValidating || size > pages.length));
    const loadMore = useCallback(() => {
        if (!enabled || isLoadingMore) return;
        if (error) {
            void mutate().catch(() => undefined);
            return;
        }
        if (hasMore) void setSize(current => current + 1).catch(() => undefined);
    }, [enabled, isLoadingMore, error, mutate, hasMore, setSize]);
    return { data, error, isLoading, isLoadingMore, isValidating, hasMore, loadMore, mutate };
}
