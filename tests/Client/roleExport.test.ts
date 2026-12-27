import { afterEach, describe, expect, test } from "bun:test";
import { privateApi } from "../../src/Client/libs/api/base";
import { createRoleExport, createRoleExportPayload, exportFileName, ROLE_EXPORT_PATH, saveExportResponse } from "../../src/Client/services/roleExport";

const originalFetch = globalThis.fetch;
afterEach(() => { globalThis.fetch = originalFetch; });

describe("role CSV export", () => {
    test("supports Excel through the same gateway endpoint", () => {
        expect(createRoleExportPayload({ isActive: false }, "xlsx")).toMatchObject({ format: "xlsx", isActive: false });
        expect(exportFileName('attachment; filename="roles.xlsx"')).toBe("roles.xlsx");
        expect(exportFileName(null, "roles.xlsx")).toBe("roles.xlsx");
    });
    test("exports all matching rows without cursor pagination and preserves false filters", () => {
        const payload = createRoleExportPayload({
            search: " editor ", isSystem: false, isActive: false,
            ...{ before: "first", after: "second", limit: 20 },
        });
        expect(payload).toEqual({
            format: "csv", search: "editor", isSystem: false, isActive: false,
            createdAtFrom: undefined, createdAtTo: undefined,
        });
        expect(payload).not.toHaveProperty("after");
        expect(payload).not.toHaveProperty("before");
        expect(payload).not.toHaveProperty("limit");
    });

    test("creates a background export job through the gateway", async () => {
        const calls: string[] = [];
        globalThis.fetch = (async (url, options) => {
            calls.push(String(url));
            expect(options?.method).toBe("POST");
            return Response.json({
                data: {
                    id: "job-1", resourceType: "roles", format: "csv", status: "Pending",
                    rowsWritten: 0, attempts: 0, fileName: "", fileSize: 0, error: "",
                    createdAt: "2026-09-25T00:00:00Z",
                },
                hasError: false,
                errors: [],
            });
        }) as typeof fetch;
        const job = await createRoleExport({}, "csv");
        expect(calls).toEqual([ROLE_EXPORT_PATH]);
        expect(job).toMatchObject({ id: "job-1", status: "Pending", format: "csv" });
    });

    test("pipes the response into the file stream without buffering a blob", async () => {
        const chunks: Uint8Array[] = [];
        const response = new Response("roles");
        response.blob = () => { throw new Error("must not buffer"); };
        await saveExportResponse(response, {
            createWritable: async () => new WritableStream({ write(chunk) { chunks.push(chunk); } }),
        });
        expect(new TextDecoder().decode(chunks[0])).toBe("roles");
    });

    test("reports backend errors instead of saving JSON as a CSV", async () => {
        globalThis.fetch = (async () => new Response(JSON.stringify({
            hasError: true, errors: ["Export failed"], data: null,
        }), { status: 502, headers: { "content-type": "application/json" } })) as typeof fetch;
        await expect(privateApi.downloadGet("/api/jobs/job-1/download")).rejects.toThrow("Export failed");
    });

    test("reads encoded names and removes path separators", () => {
        expect(exportFileName("attachment; filename*=UTF-8''vai-tr%C3%B2.csv")).toBe("vai-trò.csv");
        expect(exportFileName('attachment; filename="../roles.csv"')).toBe(".._roles.csv");
        expect(exportFileName(null)).toBe("roles.csv");
    });
});
