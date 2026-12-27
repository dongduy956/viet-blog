import { describe, expect, test } from "bun:test";
import { createPublicBatch } from "../../src/Client/libs/publicBatch";

describe("public media and author lookups", () => {
    test("shares pending IDs across feeds and fetches only new IDs on scroll", async () => {
        const calls: number[][] = [];
        const load = createPublicBatch<string>(async ids => {
            calls.push(ids);
            return Object.fromEntries(ids.map(id => [id, "/" + id]));
        });
        const first = load([1, 0, -1, 1, 2, NaN]);
        const second = load([2, 3]);
        expect(await first).toEqual({ 1: "/1", 2: "/2" });
        expect(await second).toEqual({ 2: "/2", 3: "/3" });
        await load([3, 2, 1, 4]);
        expect(calls).toEqual([[1, 2], [3], [4]]);
    });

    test("splits at 100, preserves successful items and retries only failed batches", async () => {
        const calls: number[] = [];
        const load = createPublicBatch<string>(async ids => {
            calls.push(ids.length);
            if (calls.length === 2) throw new Error("unavailable");
            return { [ids[0]]: "found" };
        });
        const ids = Array.from({ length: 102 }, (_, index) => index + 1);
        expect(await load(ids)).toEqual({ 1: "found" });
        expect(await load(ids)).toEqual({ 1: "found", 101: "found" });
        expect(calls).toEqual([100, 2, 2]);
    });

    test("does not fan out or cache a rate limit response", async () => {
        let requests = 0;
        const load = createPublicBatch<string>(async () => {
            if (++requests === 1) throw new Error("429");
            return {};
        });
        expect(await load([])).toEqual({});
        await expect(load([1, 2, 3])).rejects.toThrow("429");
        expect(requests).toBe(1);
        expect(await load([1, 2, 3])).toEqual({});
        expect(requests).toBe(2);
    });
});
