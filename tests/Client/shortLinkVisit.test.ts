import { afterEach, describe, expect, test } from "bun:test";
import { unstable_doesMiddlewareMatch as matches } from "../../src/Client/node_modules/next/experimental/testing/server";
import { config, proxy } from "../../src/Client/proxy";

const originalFetch = globalThis.fetch;
afterEach(() => { globalThis.fetch = originalFetch; });

type Call = { url: string; body: Record<string, unknown>; headers: Headers };

function answer(data: unknown, status = 200) {
    const calls: Call[] = [];
    globalThis.fetch = (async (url, options) => {
        calls.push({ url: String(url), body: JSON.parse(String(options?.body)), headers: new Headers(options?.headers) });
        return Response.json({ data, hasError: status !== 200, errors: [] }, { status });
    }) as typeof fetch;
    return calls;
}

function visit(path: string, init?: RequestInit) {
    const url = `http://localhost:3000${path}`;
    return proxy(Object.assign(new Request(url, init), { nextUrl: new URL(url) }) as never);
}

const rewriteOf = (response: Response) => response.headers.get("x-middleware-rewrite");

describe("opening a short link", () => {
    test("goes to another site without leaving a cached answer", async () => {
        const calls = answer({ state: "redirect", url: "https://example.com/a?utm_source=zalo" });

        const response = await visit("/s/Tet-2027", {
            headers: {
                host: "vietblog.vn", referer: "https://l.facebook.com/", "user-agent": "Chrome",
                "x-forwarded-for": "203.0.113.7",
            },
        });

        expect(response.status).toBe(302);
        expect(response.headers.get("location")).toBe("https://example.com/a?utm_source=zalo");
        expect(response.headers.get("cache-control")).toBe("no-store");
        expect(calls).toHaveLength(1);
        expect(calls[0].url).toEndWith("/api/short-links/Tet-2027/open");
        expect(calls[0].body).toEqual({
            referrer: "https://l.facebook.com/", userAgent: "Chrome", host: "vietblog.vn", skipCount: false,
        });
        expect(calls[0].headers.get("x-forwarded-for")).toBe("203.0.113.7");
    });

    test("also answers an address typed in capitals", async () => {
        const calls = answer({ state: "expired" });
        const response = await visit("/S/TET-2027");
        expect(new URL(rewriteOf(response)!).pathname).toBe("/s/TET-2027/expired");
        expect(calls[0].url).toEndWith("/api/short-links/TET-2027/open");

        const reached = (path: string) => matches({ config, url: `https://vietblog.vn${path}` });
        for (const path of ["/s/tet-2027", "/S/TET-2027", "/s/tet-2027/expired"]) expect(reached(path)).toBe(true);
        for (const path of ["/s", "/search", "/posts/s/tet-2027", "/"]) expect(reached(path)).toBe(false);
    });

    test("goes to a page of this site", async () => {
        answer({ state: "redirect", url: "/posts/bai-viet" });
        const response = await visit("/s/abc2345");
        expect(response.headers.get("location")).toBe("http://localhost:3000/posts/bai-viet");
    });

    test.each([
        ["password", 200], ["not_found", 404], ["disabled", 410], ["expired", 410], ["unavailable", 410],
    ])("shows a page for %s with status %i", async (state, status) => {
        answer({ state });
        const response = await visit("/s/abc2345");
        expect(response.status).toBe(status);
        expect(new URL(rewriteOf(response)!).pathname).toBe(`/s/abc2345/${state}`);
        expect(response.headers.get("cache-control")).toBe("no-store");
        expect(response.headers.get("location")).toBeNull();
    });

    test("says the link could not be opened when the service fails or answers nonsense", async () => {
        const failures: (() => void)[] = [
            () => { answer(null, 500); },
            () => { answer(null, 429); },
            () => { answer({ state: "surprise" }); },
            () => { answer({ state: "redirect", url: "" }); },
            () => { answer({ state: "redirect", url: "javascript:alert(1)" }); },
            () => { globalThis.fetch = (async () => { throw new Error("offline"); }) as unknown as typeof fetch; },
        ];
        for (const fail of failures) {
            fail();
            const response = await visit("/s/abc2345");
            expect(response.status).toBe(503);
            expect(rewriteOf(response)).toEndWith("/s/abc2345/error");
        }
    });

    test("does not follow a link back to a short link of this site", async () => {
        answer({ state: "redirect", url: "https://vietblog.vn/S/khac" });
        const response = await visit("/s/abc2345", { headers: { host: "vietblog.vn" } });
        expect(response.status).toBe(410);
    });

    test("does not count previews and HEAD requests", async () => {
        const calls = answer({ state: "redirect", url: "https://example.com" });
        await visit("/s/abc2345", { method: "HEAD" });
        await visit("/s/abc2345", { headers: { "sec-purpose": "prefetch;prerender" } });
        await visit("/s/abc2345", { headers: { purpose: "prefetch" } });
        expect(calls.map((call) => call.body.skipCount)).toEqual([true, true, true]);
    });

    test("answers impossible codes without asking the service", async () => {
        const calls = answer({ state: "redirect", url: "https://example.com" });
        for (const path of ["/s/%E0%A4%A", "/s/..%2Fshare", `/s/${"a".repeat(200)}`, "/s/a%20b"])
            expect((await visit(path)).status).toBe(404);
        expect(calls).toHaveLength(0);
    });

    test("does not serve the pages under their own address", async () => {
        const calls = answer({ state: "password" });
        const response = await visit("/s/abc2345/expired");
        expect(response.status).toBe(307);
        expect(response.headers.get("location")).toBe("http://localhost:3000/s/abc2345");
        expect(calls).toHaveLength(0);
    });
});
