import { afterEach, describe, expect, spyOn, test } from "bun:test";
import { publicApi } from "../../src/Client/libs/api/base";
import { createCategoryExport } from "../../src/Client/services/categoryExport";
import { createPostExport } from "../../src/Client/services/postExport";
import { createRoleExport } from "../../src/Client/services/roleExport";
import { createSeriesExport } from "../../src/Client/services/seriesExport";
import { createTagExport } from "../../src/Client/services/tagExport";
import { createUserExport } from "../../src/Client/services/userExport";
import {
    downloadExportJob, EXPORT_JOB_TRACKED_EVENT, getExportJob,
    readTrackedExportJobs, trackExportJob, type ExportJob,
} from "../../src/Client/services/exportJobs";

const originalFetch = globalThis.fetch;
const originalGlobals = new Map(["window", "localStorage", "sessionStorage", "document"]
    .map(name => [name, Object.getOwnPropertyDescriptor(globalThis, name)] as const));
const originalCreateObjectURL = URL.createObjectURL;
const originalRevokeObjectURL = URL.revokeObjectURL;
let timerMock: ReturnType<typeof spyOn> | undefined;

afterEach(() => {
    globalThis.fetch = originalFetch;
    URL.createObjectURL = originalCreateObjectURL;
    URL.revokeObjectURL = originalRevokeObjectURL;
    timerMock?.mockRestore();
    timerMock = undefined;
    for (const [name, descriptor] of originalGlobals) {
        if (descriptor) Object.defineProperty(globalThis, name, descriptor);
        else Reflect.deleteProperty(globalThis, name);
    }
});

function exportJob(id = "42", resourceType = "roles"): ExportJob {
    return {
        id, resourceType, format: "xlsx", status: "Pending",
        rowsWritten: 12, attempts: 1, fileName: "", fileSize: 64, error: "",
        createdAt: new Date().toISOString(),
    };
}

function browserStorage() {
    const values = new Map<string, string>();
    const events: Event[] = [];
    const storage = {
        getItem: (key: string) => values.get(key) ?? null,
        setItem: (key: string, value: string) => values.set(key, value),
        removeItem: (key: string) => values.delete(key),
    };
    Object.defineProperty(globalThis, "localStorage", { configurable: true, value: storage });
    Object.defineProperty(globalThis, "sessionStorage", {
        configurable: true,
        value: { getItem: () => null, setItem: () => {}, removeItem: () => {} },
    });
    Object.defineProperty(globalThis, "window", {
        configurable: true, value: { dispatchEvent: (event: Event) => { events.push(event); return true; } },
    });
    return { storage, events };
}

describe("export job response types and tracking", () => {
    const creators = [
        ["roles", createRoleExport], ["users", createUserExport], ["posts", createPostExport],
        ["categories", createCategoryExport], ["series", createSeriesExport], ["tags", createTagExport],
    ] as const;

    test.each(creators)("preserves string job IDs and numeric metadata for %s", async (resourceType, createExport) => {
        globalThis.fetch = (async () => Response.json({ data: exportJob("42", resourceType), hasError: false, errors: [] })) as typeof fetch;

        const job = await createExport({}, "xlsx");

        expect(job.id).toBe("42");
        expect(typeof job.id).toBe("string");
        expect(job.rowsWritten).toBe(12);
        expect(job.fileSize).toBe(64);
    });

    test("retains numeric-looking string fields in public API responses", async () => {
        const data = { id: "007", ids: ["001", "002"], value: "42", postId: 42, nested: { id: "009" } };
        globalThis.fetch = (async () => Response.json({ data, hasError: false, errors: [] })) as typeof fetch;

        expect((await publicApi.get("/api/test")).data).toEqual(data);
    });

    test("tracks numeric-looking job IDs as strings matching WebSocket messages", async () => {
        const browser = browserStorage();
        globalThis.fetch = (async () => Response.json({ data: exportJob(), hasError: false, errors: [] })) as typeof fetch;
        const job = await createRoleExport({}, "xlsx");

        trackExportJob(job);

        const tracked = readTrackedExportJobs();
        expect(tracked).toHaveLength(1);
        expect(tracked[0].id).toBe("42");
        expect(tracked.find(item => item.id === "42")).toBeDefined();
        expect(browser.events[0].type).toBe(EXPORT_JOB_TRACKED_EVENT);
        expect((browser.events[0] as CustomEvent).detail.jobId).toBe("42");
    });

    test("recovers safe numeric job IDs previously saved by the client", () => {
        const browser = browserStorage();
        const job = exportJob();
        browser.storage.setItem("devpulse_export_jobs", JSON.stringify([{ ...job, id: 42 }]));

        expect(readTrackedExportJobs()).toEqual([{
            id: "42", resourceType: "roles", format: "xlsx", createdAt: job.createdAt,
        }]);
    });

    test("does not recover invalid or imprecise numeric job IDs", () => {
        const browser = browserStorage();
        browser.storage.setItem("devpulse_export_jobs", JSON.stringify(
            [0, -1, 1.5, Number.MAX_SAFE_INTEGER + 1].map(id => ({ ...exportJob(), id })),
        ));

        expect(readTrackedExportJobs()).toEqual([]);
    });

    test("canonicalizes legacy numeric IDs before deduplicating and dispatching watch events", () => {
        const browser = browserStorage();
        trackExportJob(exportJob());

        trackExportJob({ ...exportJob(), id: 42 } as unknown as ExportJob);

        expect(readTrackedExportJobs()).toHaveLength(1);
        expect((browser.events[1] as CustomEvent).detail.jobId).toBe("42");
    });

    test("completed job responses retain the same ID as tracked jobs", async () => {
        browserStorage();
        trackExportJob(exportJob());
        globalThis.fetch = (async () => Response.json({
            data: { ...exportJob(), status: "Completed" }, hasError: false, errors: [],
        })) as typeof fetch;

        const job = await getExportJob("42");

        expect(job.status).toBe("Completed");
        expect(job.id).toBe(readTrackedExportJobs()[0].id);
    });

    test.each(["csv", "xlsx"] as const)("downloads the completed %s file with its server filename", async format => {
        browserStorage();
        const requests: string[] = [];
        const blobs: Blob[] = [];
        const revoked: string[] = [];
        const timers: Array<() => void> = [];
        let clicked = 0;
        let removed = false;
        const link = { href: "", download: "", click: () => { clicked++; }, remove: () => { removed = true; } };
        Object.defineProperty(globalThis, "document", {
            configurable: true, value: {
                createElement: (tag: string) => { expect(tag).toBe("a"); return link; },
                body: { appendChild: (element: unknown) => expect(element).toBe(link) },
            },
        });
        URL.createObjectURL = blob => { blobs.push(blob as Blob); return "blob:export-42"; };
        URL.revokeObjectURL = url => { revoked.push(url); };
        timerMock = spyOn(globalThis, "setTimeout").mockImplementation(((callback: () => void, delay: number) => {
            expect(delay).toBe(60_000);
            timers.push(callback);
            return 0;
        }) as unknown as typeof setTimeout);
        globalThis.fetch = (async url => {
            requests.push(String(url));
            if (String(url).endsWith("/download")) {
                return new Response(`${format}-content`, { headers: {
                    "content-type": format === "xlsx" ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "text/csv",
                    "content-disposition": `attachment; filename*=UTF-8''posts%20export.${format}`,
                } });
            }
            return Response.json({
                data: { ...exportJob("42", "posts"), format, status: String(url).endsWith("/jobs/42") ? "Completed" : "Pending" },
                hasError: false, errors: [],
            });
        }) as typeof fetch;

        trackExportJob(await createPostExport({}, format));
        const tracked = readTrackedExportJobs()[0];
        const completed = await getExportJob(tracked.id);
        await downloadExportJob(completed.id, tracked.resourceType);

        expect(requests).toEqual(["/api/posts/export/jobs", "/api/jobs/42", "/api/jobs/42/download"]);
        expect(clicked).toBe(1);
        expect(removed).toBe(true);
        expect(link.download).toBe(`posts export.${format}`);
        expect(link.href).toBe("blob:export-42");
        expect(blobs).toHaveLength(1);
        expect(await blobs[0].text()).toBe(`${format}-content`);
        expect(revoked).toEqual([]);
        timers[0]();
        expect(revoked).toEqual(["blob:export-42"]);
    });
});
