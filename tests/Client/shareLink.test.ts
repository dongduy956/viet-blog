import { afterEach, beforeEach, describe, expect, test } from "bun:test";
import { copyText, shareUrl } from "../../src/Client/libs/shareLink";

const original = {
    fetch: globalThis.fetch,
    window: Object.getOwnPropertyDescriptor(globalThis, "window"),
    navigator: Object.getOwnPropertyDescriptor(globalThis, "navigator"),
    ClipboardItem: Object.getOwnPropertyDescriptor(globalThis, "ClipboardItem"),
};
const longUrl = "https://vietblog.vn/posts/bai-viet";
const define = (name: string, value: unknown) =>
    Object.defineProperty(globalThis, name, { value, configurable: true, writable: true });

beforeEach(() => define("window", { location: { origin: "https://vietblog.vn" } }));
afterEach(() => {
    globalThis.fetch = original.fetch;
    for (const name of ["window", "navigator", "ClipboardItem"] as const) {
        const descriptor = original[name];
        if (descriptor) Object.defineProperty(globalThis, name, descriptor);
        else delete (globalThis as Record<string, unknown>)[name];
    }
});

describe("share link", () => {
    test("uses the short link of the page", async () => {
        globalThis.fetch = (async (url, options) => {
            expect(String(url)).toBe("/api/short-links/share");
            expect(JSON.parse(String(options?.body))).toEqual({ postId: 42 });
            return Response.json({ data: { code: "abc2345" }, hasError: false, errors: [] });
        }) as typeof fetch;
        expect(await shareUrl({ postId: 42 }, longUrl)).toBe("https://vietblog.vn/s/abc2345");
    });

    test("falls back to the long address on any failure", async () => {
        const answers = [
            async () => Response.json({ data: null, hasError: true, errors: ["x"] }, { status: 409 }),
            async () => Response.json({ data: {}, hasError: false, errors: [] }),
            async () => new Response("<html>", { status: 200 }),
            async () => { throw new TypeError("offline"); },
        ];
        for (const reply of answers) {
            globalThis.fetch = reply as unknown as typeof fetch;
            expect(await shareUrl({ authorId: 7 }, longUrl)).toBe(longUrl);
        }
    });

    test("does not wait longer than three seconds", async () => {
        globalThis.fetch = ((_: unknown, options?: RequestInit) => new Promise((_, reject) => {
            options?.signal?.addEventListener("abort", () => reject(options.signal!.reason));
        })) as typeof fetch;
        const start = performance.now();
        expect(await shareUrl({ postId: 1 }, longUrl)).toBe(longUrl);
        expect(performance.now() - start).toBeLessThan(3_500);
    });
});

describe("copying text that is still loading", () => {
    test("hands the promise to the clipboard at once, as Safari demands", async () => {
        const written: Promise<Blob>[] = [];
        define("ClipboardItem", class { constructor(data: Record<string, Promise<Blob>>) { written.push(data["text/plain"]); } });
        let resolve = (_: string) => {};
        define("navigator", { clipboard: { write: async () => { await written[0]; }, writeText: async () => { throw new Error("unused"); } } });
        const copying = copyText(new Promise<string>((done) => { resolve = done; }));
        expect(written).toHaveLength(1);
        resolve("https://vietblog.vn/s/abc");
        await copying;
        expect(await (await written[0]).text()).toBe("https://vietblog.vn/s/abc");
    });

    test("writes plain text where that is not supported", async () => {
        const copied: string[] = [];
        define("ClipboardItem", undefined);
        define("navigator", { clipboard: { writeText: async (text: string) => { copied.push(text); } } });
        await copyText(Promise.resolve("a"));

        define("ClipboardItem", class {});
        define("navigator", {
            clipboard: { write: async () => { throw new TypeError("no promises"); }, writeText: async (text: string) => { copied.push(text); } },
        });
        await copyText(Promise.resolve("b"));
        expect(copied).toEqual(["a", "b"]);
    });
});
