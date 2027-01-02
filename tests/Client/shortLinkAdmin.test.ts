import { afterEach, describe, expect, test } from "bun:test";
import {
    createShortLinkExport,
    newShortLink,
    normalizeShortLinkSearch,
    shortLinkChanges,
    shortLinkProblem,
    shortLinksPath,
    suggestPassword,
    type ShortLink,
    type ShortLinkFields,
} from "../../src/Client/services/shortLinkService";
import { ApiError } from "../../src/Client/libs/api/base";

const originalFetch = globalThis.fetch;
afterEach(() => { globalThis.fetch = originalFetch; });

const link: ShortLink = {
    id: 7, code: "tet-2027", shortUrl: "https://vietblog.vn/s/tet-2027", targetType: "url", targetId: 0,
    targetLabel: "https://example.com/a", targetUrl: "https://example.com/a", targetAvailable: true, isShared: false,
    note: "Đối tác", utmSource: "zalo", utmMedium: "", utmCampaign: "", hasPassword: true,
    expiresAt: "2027-02-01T00:00:00.1234560Z", isActive: true, status: "active", clickCount: 3, lastClickedAt: "",
    createdByName: "Admin", createdAt: "", updatedAt: "",
};
const fields: ShortLinkFields = {
    targetType: "url", targetUrl: "https://example.com/a", note: "Đối tác", utmSource: "zalo",
    passwordMode: "keep", expiresAt: "2027-02-01T00:00:00.123Z", isActive: true,
};

describe("search for short links", () => {
    test.each([
        ["  Tết 2027 ", "Tết 2027"],
        ["https://vietblog.vn/s/Tet-2027", "Tet-2027"],
        ["vietblog.vn/s/tet-2027?fbclid=1", "tet-2027"],
        ["/s/tet-2027/", "tet-2027"],
        // The Gateway rejects text such as "utm_content=" in an address.
        ["https://example.com/a?utm_content=b#top", "https://example.com/a"],
        ["example.com/a?utm_content=b", "example.com/a"],
        ["https://example.com/shop/s/ao", "https://example.com/shop/s/ao"],
        // The server knows a post by its name in the address and an author by the path.
        ["https://vietblog.vn/posts/bai-viet?utm_source=zalo#top", "bai-viet"],
        ["/posts/bai-viet", "bai-viet"],
        ["vietblog.vn/authors/12/", "/authors/12"],
        ["https://example.com/blog/posts/a", "https://example.com/blog/posts/a"],
        ["Có gì mới? Xem ngay", "Có gì mới? Xem ngay"],
        ["onclick=1", "onclick 1"],
        ["", ""],
    ])("%p becomes %p", (input, expected) => {
        expect(normalizeShortLinkSearch(input)).toBe(expected);
    });

    test("only sends chosen filters", () => {
        expect(shortLinksPath({ limit: 50 })).toBe("/api/admin/short-links?limit=50");
        expect(shortLinksPath({ search: "a b", status: "expired", hasPassword: false, sort: "clicks", after: "x=" }))
            .toBe("/api/admin/short-links?search=a+b&status=expired&hasPassword=false&sort=clicks&after=x%3D");
    });
});

describe("saving a short link", () => {
    test("sends nothing that was not changed", () => {
        expect(shortLinkChanges(link, fields)).toEqual({});
    });

    test("sends cleared values as empty text", () => {
        expect(shortLinkChanges(link, { ...fields, note: " ", utmSource: undefined, passwordMode: "remove", expiresAt: undefined, isActive: false }))
            .toEqual({ note: "", utmSource: "", password: "", expiresAt: "", isActive: false });
    });

    test("sends a new target as a whole and a new password as typed", () => {
        expect(shortLinkChanges(link, { ...fields, targetType: "post", targetId: 42, passwordMode: "set", password: " abc 123 " }))
            .toEqual({ targetType: "post", targetId: 42, password: " abc 123 " });
        expect(shortLinkChanges(link, { ...fields, targetUrl: " https://example.com/b " }))
            .toEqual({ targetType: "url", targetUrl: "https://example.com/b" });
    });

    test("only touches the note and state of a link from the share button", () => {
        const shared = { ...link, isShared: true, hasPassword: false, utmSource: "", expiresAt: "" };
        expect(shortLinkChanges(shared, { ...fields, note: "mới", utmSource: "x", targetUrl: "https://khac.vn", expiresAt: "2028-01-01T00:00:00Z" }))
            .toEqual({ note: "mới" });
    });

    test("creates with the filled in fields", () => {
        expect(newShortLink({ targetType: "url", targetUrl: " https://a.vn ", code: " Tet ", passwordMode: "set", password: "123456", isActive: true }))
            .toEqual({ code: "Tet", targetType: "url", targetUrl: "https://a.vn", note: "", utmSource: "", utmMedium: "", utmCampaign: "", password: "123456", expiresAt: "", isActive: true });
        expect(newShortLink({ targetType: "author", targetId: 5, targetUrl: "https://a.vn", passwordMode: "remove", password: "123456", isActive: true }))
            .toMatchObject({ code: "", targetType: "author", targetId: 5, targetUrl: "", password: "" });
    });

    test("completes an address typed without https", () => {
        const create = (targetUrl: string) => newShortLink({ targetType: "url", targetUrl, passwordMode: "keep", isActive: true }).targetUrl;
        expect(create("example.com/khuyen-mai")).toBe("https://example.com/khuyen-mai");
        expect(create("http://example.com")).toBe("http://example.com");
        expect(create("ftp://example.com")).toBe("ftp://example.com");
        expect(create(" ")).toBe("");
        expect(shortLinkChanges(link, { ...fields, targetUrl: link.targetUrl.replace("https://", "") })).toEqual({});
    });

    test("points at the field a refusal is about", () => {
        const refuse = (status: number, message: string) => shortLinkProblem(new ApiError(message, status, { data: null, hasError: true, errors: [message] } as never));
        expect(refuse(409, "This name is already in use.")).toBe("code");
        expect(refuse(400, "Enter a public web address that is not itself a short link.")).toBe("targetUrl");
        expect(refuse(400, "Choose a published post.")).toBe("targetId");
        expect(refuse(400, "Choose an existing author.")).toBe("targetId");
        expect(refuse(400, "Choose a time in the future.")).toBe("expiresAt");
        expect(refuse(500, "boom")).toBeNull();
        expect(shortLinkProblem(new Error("offline"))).toBeNull();
    });

    test("suggests passwords that are easy to read out", () => {
        const passwords = new Set(Array.from({ length: 50 }, suggestPassword));
        expect(passwords.size).toBe(50);
        for (const password of passwords) expect(password).toMatch(/^[2-9a-hjkmnp-z]{10}$/);
    });
});

test("exports with the filters of the list", async () => {
    const calls: [string, unknown][] = [];
    globalThis.fetch = (async (url, options) => {
        calls.push([String(url), JSON.parse(String(options?.body))]);
        return Response.json({ data: { id: "1", status: "Pending" }, hasError: false, errors: [] });
    }) as typeof fetch;
    await createShortLinkExport({ search: "tet", status: "active", origin: "admin", hasPassword: true, sort: "clicks", after: "x", limit: 50 }, "xlsx");
    expect(calls).toEqual([["/api/admin/short-links/export/jobs",
        { format: "xlsx", search: "tet", status: "active", origin: "admin", hasPassword: true }]]);
});
