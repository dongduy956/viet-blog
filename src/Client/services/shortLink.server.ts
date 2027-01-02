/** Pages shown instead of the target, with the status code they answer. */
export const SHORT_LINK_PAGES = {
    password: 200,
    not_found: 404,
    disabled: 410,
    expired: 410,
    unavailable: 410,
    error: 503,
} as const;

export type ShortLinkPage = keyof typeof SHORT_LINK_PAGES;
export type ShortLinkAnswer = { target: URL } | { page: ShortLinkPage };

const TIMEOUT_MS = 5_000;
const CODE = /^[a-z0-9-]{1,50}$/i;

function gatewayUrl() {
    return (process.env.GATEWAY_URL?.trim() || "http://localhost:5000").replace(/\/+$/, "");
}

function isPage(state: unknown): state is ShortLinkPage {
    return typeof state === "string" && state in SHORT_LINK_PAGES;
}

/** Prefetches and HEAD requests come from a browser or a tool getting ready, not from a person opening the link. */
function isPreparation(method: string, headers: Headers) {
    return method === "HEAD" ||
        ["purpose", "sec-purpose", "x-purpose", "x-moz"].some((name) => /prefetch|preview|prerender/i.test(headers.get(name) ?? ""));
}

/** Asks where a short link leads. Never throws. */
export async function openShortLink(code: string, method: string, headers: Headers, base: URL): Promise<ShortLinkAnswer> {
    if (!CODE.test(code)) return { page: "not_found" };
    const host = headers.get("x-forwarded-host") ?? headers.get("host") ?? base.host;
    const visitor = headers.get("x-forwarded-for");

    try {
        const response = await fetch(`${gatewayUrl()}/api/short-links/${code}/open`, {
            method: "POST",
            headers: { "Content-Type": "application/json", ...(visitor && { "X-Forwarded-For": visitor }) },
            body: JSON.stringify({
                referrer: headers.get("referer") ?? "",
                userAgent: headers.get("user-agent") ?? "",
                host,
                skipCount: isPreparation(method, headers),
            }),
            cache: "no-store",
            signal: AbortSignal.timeout(TIMEOUT_MS),
        });
        if (!response.ok) return { page: "error" };

        const { data } = (await response.json()) as { data?: { state?: string; url?: string } };
        if (data?.state !== "redirect") return { page: isPage(data?.state) ? data.state : "error" };
        if (!data.url) return { page: "error" };

        const target = new URL(data.url, base);
        if (target.protocol !== "http:" && target.protocol !== "https:") return { page: "error" };
        // A short link to a short link of this site could go round in circles.
        const isOwnSite = target.host === base.host || target.host === host;
        return isOwnSite && /^\/s(\/|$)/i.test(target.pathname) ? { page: "unavailable" } : { target };
    } catch {
        return { page: "error" };
    }
}
