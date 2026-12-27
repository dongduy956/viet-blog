import { afterEach, describe, expect, test } from "bun:test";
import {
    COMMENT_EXPORT_PATH,
    createCommentExport,
    createCommentExportPayload,
} from "../../src/Client/services/commentExport";

const originalFetch = globalThis.fetch;
afterEach(() => { globalThis.fetch = originalFetch; });

describe("comment export", () => {
    test("preserves comment filters and removes cursor pagination", () => {
        const payload = createCommentExportPayload({
            search: " phản hồi ",
            status: "approved",
            postId: 42,
            createdAtFrom: "2026-10-01T00:00:00.000Z",
            createdAtTo: "2026-10-11T23:59:59.999Z",
            ...{ before: "first", after: "second", limit: 50 },
        });

        expect(payload).toEqual({
            format: "csv",
            search: "phản hồi",
            status: "approved",
            postId: 42,
            createdAtFrom: "2026-10-01T00:00:00.000Z",
            createdAtTo: "2026-10-11T23:59:59.999Z",
        });
        expect(payload).not.toHaveProperty("before");
        expect(payload).not.toHaveProperty("after");
        expect(payload).not.toHaveProperty("limit");
    });

    test("creates a background comment export job through the gateway", async () => {
        const calls: string[] = [];
        globalThis.fetch = (async (url, options) => {
            calls.push(String(url));
            expect(options?.method).toBe("POST");
            return Response.json({
                data: {
                    id: "job-comment-1",
                    resourceType: "comments",
                    format: "xlsx",
                    status: "Pending",
                    rowsWritten: 0,
                    attempts: 0,
                    fileName: "",
                    fileSize: 0,
                    error: "",
                    createdAt: "2026-10-11T00:00:00Z",
                },
                hasError: false,
                errors: [],
            });
        }) as typeof fetch;

        const job = await createCommentExport({ status: "pending" }, "xlsx");

        expect(calls).toEqual([COMMENT_EXPORT_PATH]);
        expect(job).toMatchObject({
            id: "job-comment-1",
            resourceType: "comments",
            status: "Pending",
            format: "xlsx",
        });
    });
});
