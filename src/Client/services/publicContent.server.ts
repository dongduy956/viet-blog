import { cache } from "react";
import { headers } from "next/headers";
import type {
    CategoryProfileMessage, ListPostsResponse, ListSeriesResponse, PostDto, PublicUserProfileMessage, SeriesProfileMessage,
} from "@/libs/api";
import { getGatewayUrl } from "./siteSettings.server";

const TIMEOUT_MS = 5_000;

/** "missing" is an answer. "unavailable" is not: the browser should try again itself. */
export type Loaded<T> = { state: "ok"; value: T } | { state: "missing" } | { state: "unavailable" };

export function getSiteUrl() {
    const configured = process.env.SITE_URL?.trim();
    return new URL(configured || "http://localhost:3000").origin;
}

async function load<T>(path: string, options: RequestInit & { next?: { revalidate: number } }): Promise<Loaded<T>> {
    try {
        const response = await fetch(getGatewayUrl() + path, { ...options, signal: AbortSignal.timeout(TIMEOUT_MS) });
        if (response.status === 404 || response.status === 400) return { state: "missing" };
        if (!response.ok) return { state: "unavailable" };
        const body = (await response.json()) as { data?: T; hasError?: boolean };
        return body.hasError || body.data == null ? { state: "unavailable" } : { state: "ok", value: body.data };
    } catch {
        return { state: "unavailable" };
    }
}

/** Shared by all visitors for some minutes. */
const loadShared = <T>(path: string, revalidate = 300) => load<T>(path, { next: { revalidate } });

/** Always current. The address of the visitor goes along, so that the Gateway limits people and not this server. */
async function loadFresh<T>(path: string) {
    const forwarded = (await headers()).get("x-forwarded-for");
    return load<T>(path, { cache: "no-store", headers: forwarded ? { "x-forwarded-for": forwarded } : {} });
}

export const loadPost = cache(async (slug: string): Promise<Loaded<PostDto>> => {
    const result = await loadFresh<{ post?: PostDto }>(`/api/posts/slug/${encodeURIComponent(slug)}`);
    if (result.state !== "ok") return result;
    return result.value.post ? { state: "ok", value: result.value.post } : { state: "missing" };
});

export const loadAuthor = cache((identifier: string | number) =>
    loadShared<PublicUserProfileMessage>(`/api/authors/${encodeURIComponent(String(identifier))}`));

export const loadMediaUrl = cache(async (mediaId?: number) => {
    if (!mediaId) return undefined;
    const result = await loadShared<{ urls?: Record<number, string> }>(`/api/media/urls?ids=${mediaId}`);
    return result.state === "ok" ? result.value.urls?.[mediaId] : undefined;
});

export const loadCategories = cache(async (): Promise<Loaded<CategoryProfileMessage[]>> => {
    const result = await loadShared<{ categories?: CategoryProfileMessage[] }>("/api/posts/overview");
    return result.state === "ok" ? { state: "ok", value: result.value.categories ?? [] } : result;
});

export const loadSeriesBySlug = cache(async (slug: string): Promise<Loaded<SeriesProfileMessage>> => {
    const result = await loadShared<{ series?: SeriesProfileMessage }>(`/api/posts/series/slug/${encodeURIComponent(slug)}`, 60);
    if (result.state !== "ok") return result;
    return result.value.series ? { state: "ok", value: result.value.series } : { state: "missing" };
});

export async function loadLatestPosts(limit: number) {
    const result = await loadShared<ListPostsResponse>(`/api/posts?limit=${limit}&sortBy=newest`);
    return result.state === "ok" ? result.value.posts ?? [] : [];
}

/** Everything a search engine should know, newest first. 50 pages of 100 posts stay below the limit of the Gateway. */
export async function loadSitemapContent() {
    const posts: PostDto[] = [];
    let after = "";
    for (let page = 0; page < 50; page++) {
        const result = await loadShared<ListPostsResponse>(
            `/api/posts?limit=100&sortBy=newest${after ? `&after=${encodeURIComponent(after)}` : ""}`, 3600);
        if (result.state !== "ok") break;
        posts.push(...result.value.posts ?? []);
        after = result.value.after ?? "";
        if (!after) break;
    }
    const categories = await loadCategories();
    const series = await loadShared<ListSeriesResponse>("/api/posts/series?limit=100", 3600);
    return {
        posts,
        categories: categories.state === "ok" ? categories.value : [],
        series: series.state === "ok" ? series.value.series ?? [] : [],
    };
}
