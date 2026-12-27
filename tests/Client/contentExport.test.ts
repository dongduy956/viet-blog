import { afterEach, describe, expect, test } from "bun:test";
import {
    CATEGORY_EXPORT_PATH,
    createCategoryExport,
    createCategoryExportPayload,
} from "../../src/Client/services/categoryExport";
import {
    createPostExportPayload,
    POST_EXPORT_PATH,
} from "../../src/Client/services/postExport";
import {
    createSeriesExportPayload,
    SERIES_EXPORT_PATH,
} from "../../src/Client/services/seriesExport";
import {
    createTagExportPayload,
    TAG_EXPORT_PATH,
} from "../../src/Client/services/tagExport";

const originalFetch = globalThis.fetch;
afterEach(() => { globalThis.fetch = originalFetch; });

describe("content exports", () => {
    test("post export preserves filters, removes cursors and deduplicates arrays", () => {
        const payload = createPostExportPayload({
            search: " markdown ",
            authorIds: [3, 3, 5],
            categoryIds: [7, 7],
            statuses: [" published ", "published", "draft"],
            isFeatured: false,
            tagIds: [11, 12, 11],
            seriesIds: [20, 20],
            createdAtFrom: "2026-09-01T00:00:00.000Z",
            createdAtTo: "2026-09-26T23:59:59.999Z",
            ...{ before: "first", after: "second", limit: 20 },
        });

        expect(payload).toEqual({
            format: "csv",
            search: "markdown",
            authorIds: [3, 5],
            categoryIds: [7],
            statuses: ["published", "draft"],
            isFeatured: false,
            tagIds: [11, 12],
            seriesIds: [20],
            createdAtFrom: "2026-09-01T00:00:00.000Z",
            createdAtTo: "2026-09-26T23:59:59.999Z",
            publishedAtFrom: undefined,
            publishedAtTo: undefined,
        });
        expect(payload).not.toHaveProperty("before");
        expect(payload).not.toHaveProperty("after");
        expect(payload).not.toHaveProperty("limit");
    });

    test("taxonomy exports share filter semantics and distinct endpoints", () => {
        expect(createCategoryExportPayload({ search: " backend ", isActive: false }, "xlsx")).toEqual({
            format: "xlsx",
            search: "backend",
            isActive: false,
            createdAtFrom: undefined,
            createdAtTo: undefined,
        });
        expect(createSeriesExportPayload({}, "csv")).toMatchObject({ format: "csv" });
        expect(createTagExportPayload({}, "csv")).toMatchObject({ format: "csv" });
        expect([POST_EXPORT_PATH, CATEGORY_EXPORT_PATH, SERIES_EXPORT_PATH, TAG_EXPORT_PATH]).toEqual([
            "/api/posts/export/jobs",
            "/api/posts/categories/export/jobs",
            "/api/posts/series/export/jobs",
            "/api/posts/tags/export/jobs",
        ]);
    });

    test("creates a background taxonomy export job through the gateway", async () => {
        const calls: string[] = [];
        globalThis.fetch = (async (url, options) => {
            calls.push(String(url));
            expect(options?.method).toBe("POST");
            return Response.json({
                data: {
                    id: "job-category-1",
                    resourceType: "categories",
                    format: "csv",
                    status: "Pending",
                    rowsWritten: 0,
                    attempts: 0,
                    fileName: "",
                    fileSize: 0,
                    error: "",
                    createdAt: "2026-09-26T00:00:00Z",
                },
                hasError: false,
                errors: [],
            });
        }) as typeof fetch;

        const job = await createCategoryExport({ search: "api" }, "csv");
        expect(calls).toEqual([CATEGORY_EXPORT_PATH]);
        expect(job).toMatchObject({ id: "job-category-1", resourceType: "categories", status: "Pending" });
    });
});
