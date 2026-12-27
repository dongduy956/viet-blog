import { afterEach, describe, expect, test } from "bun:test";
import {
    createUserExport,
    createUserExportPayload,
    USER_EXPORT_PATH,
} from "../../src/Client/services/userExport";

const originalFetch = globalThis.fetch;
afterEach(() => { globalThis.fetch = originalFetch; });

describe("user export", () => {
    test("exports all matching users without cursor pagination and preserves false filters", () => {
        const payload = createUserExportPayload({
            search: " writer ",
            isActive: false,
            roleIds: [7, 7, 3],
            createdAtFrom: "2026-09-01T00:00:00.000Z",
            createdAtTo: "2026-09-24T23:59:59.999Z",
            ...{ before: "first", after: "second", limit: 50 },
        });

        expect(payload).toEqual({
            format: "csv",
            search: "writer",
            isActive: false,
            roleIds: [7, 3],
            createdAtFrom: "2026-09-01T00:00:00.000Z",
            createdAtTo: "2026-09-24T23:59:59.999Z",
        });
        expect(payload).not.toHaveProperty("after");
        expect(payload).not.toHaveProperty("before");
        expect(payload).not.toHaveProperty("limit");
    });

    test("creates a background user export job through the gateway", async () => {
        const calls: string[] = [];
        globalThis.fetch = (async (url, options) => {
            calls.push(String(url));
            expect(options?.method).toBe("POST");
            return Response.json({
                data: {
                    id: "job-user-1", resourceType: "users", format: "xlsx", status: "Pending",
                    rowsWritten: 0, attempts: 0, fileName: "", fileSize: 0, error: "",
                    createdAt: "2026-09-25T00:00:00Z",
                },
                hasError: false,
                errors: [],
            });
        }) as typeof fetch;

        const job = await createUserExport({ isActive: true, roleIds: [2] }, "xlsx");

        expect(calls).toEqual([USER_EXPORT_PATH]);
        expect(job).toMatchObject({
            id: "job-user-1",
            resourceType: "users",
            status: "Pending",
            format: "xlsx",
        });
    });
});
