import { afterEach, describe, expect, test } from "bun:test";
import {
    getSystemNotifications,
    SYSTEM_NOTIFICATION_EVENT,
    upsertSystemNotification,
} from "../../src/Client/services/systemNotifications";

const originalFetch = globalThis.fetch;
const originalWindow = Object.getOwnPropertyDescriptor(globalThis, "window");

afterEach(() => {
    globalThis.fetch = originalFetch;
    if (originalWindow) Object.defineProperty(globalThis, "window", originalWindow);
    else Reflect.deleteProperty(globalThis, "window");
});

describe("system notification history", () => {
    test("loads transfer history from the API and maps completed jobs", async () => {
        const requests: string[] = [];
        globalThis.fetch = (async (input) => {
            requests.push(String(input));
            return Response.json({
                data: {
                    jobs: [
                        {
                            id: "101",
                            jobType: "Export",
                            resourceType: "posts",
                            format: "xlsx",
                            status: "Completed",
                            rowsWritten: 12,
                            fileName: "posts.xlsx",
                            createdAt: "2026-10-17T01:00:00Z",
                            completedAt: "2026-10-17T01:01:00Z",
                        },
                        {
                            id: "102",
                            jobType: "Import",
                            resourceType: "users",
                            format: "csv",
                            status: "Completed",
                            rowsWritten: 7,
                            fileName: "users-import-errors.csv",
                            resultJson: JSON.stringify({ Created: 4, Updated: 2, Failed: 1 }),
                            createdAt: "2026-10-17T02:00:00Z",
                            completedAt: "2026-10-17T02:01:00Z",
                        },
                    ],
                },
                hasError: false,
                errors: [],
            });
        }) as typeof fetch;

        const notifications = await getSystemNotifications(12);

        expect(requests).toEqual(["/api/jobs/history?limit=12"]);
        expect(notifications).toHaveLength(2);
        expect(notifications[0]).toMatchObject({
            id: "export-101",
            jobId: "101",
            kind: "export",
            status: "success",
            title: "Xuất bài viết thành công",
            description: "posts.xlsx",
            canDownload: true,
            updatedAt: "2026-10-17T01:01:00Z",
        });
        expect(notifications[1]).toMatchObject({
            id: "import-102",
            kind: "import",
            status: "warning",
            title: "Đã nhập người dùng, có dòng lỗi",
            description: "Đã đọc 7 dòng; tạo 4, cập nhật 2, lỗi 1.",
            canDownload: true,
        });
    });

    test("maps pending, processing and failed jobs without enabling downloads", async () => {
        globalThis.fetch = (async () => Response.json({
            data: {
                jobs: [
                    {
                        id: "201", jobType: "Import", resourceType: "roles", format: "csv",
                        status: "Pending", rowsWritten: 0, createdAt: "2026-10-17T03:00:00Z",
                    },
                    {
                        id: "202", jobType: "Export", resourceType: "tags", format: "csv",
                        status: "Processing", rowsWritten: 0, createdAt: "2026-10-17T03:01:00Z",
                    },
                    {
                        id: "203", jobType: "Import", resourceType: "categories", format: "csv",
                        status: "Failed", rowsWritten: 3, error: "Invalid file",
                        createdAt: "2026-10-17T03:02:00Z",
                    },
                ],
            },
            hasError: false,
            errors: [],
        })) as typeof fetch;

        const notifications = await getSystemNotifications();

        expect(notifications.map(item => item.status)).toEqual(["pending", "processing", "error"]);
        expect(notifications.map(item => item.canDownload)).toEqual([false, false, false]);
        expect(notifications[2].description).toBe("Invalid file");
    });

    test("dispatches a refresh event with the latest job status", () => {
        const events: Event[] = [];
        Object.defineProperty(globalThis, "window", {
            configurable: true,
            value: { dispatchEvent: (event: Event) => { events.push(event); return true; } },
        });

        upsertSystemNotification({ status: "success" });

        expect(events).toHaveLength(1);
        expect(events[0].type).toBe(SYSTEM_NOTIFICATION_EVENT);
        expect((events[0] as CustomEvent<{ status: string }>).detail).toEqual({ status: "success" });
    });
});
