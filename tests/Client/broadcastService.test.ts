import { afterEach, describe, expect, test } from "bun:test";
import {
  BROADCAST_PREVIEW_PATH,
  BROADCASTS_PATH,
  applyBroadcastJobSocketMessage,
  createBroadcast,
  createBroadcastExport,
  getBroadcastDetail,
  getBroadcastJob,
  listBroadcasts,
  parseBroadcastJobResult,
  previewBroadcast,
  type CreateBroadcastPayload,
} from "../../src/Client/services/broadcastService";

const originalFetch = globalThis.fetch;

afterEach(() => {
  globalThis.fetch = originalFetch;
});

function job(id: string | number = "42") {
  return {
    id,
    jobType: "Broadcast",
    resourceType: "broadcasts",
    format: "email",
    status: "Pending",
    rowsWritten: 0,
    attempts: 0,
    error: "",
    resultJson: "",
    createdAt: "2026-10-04T00:00:00Z",
    scheduledAt: "2026-10-05T02:30:00Z",
  };
}

describe("broadcast service", () => {
  test("creates a background export with list filters only", async () => {
    let requestBody = "";
    globalThis.fetch = (async (input, init) => {
      expect(String(input)).toBe(`${BROADCASTS_PATH}/export/jobs`);
      expect(init?.method).toBe("POST");
      requestBody = typeof init?.body === "string" ? init.body : "";
      return Response.json({
        data: {
          id: "77",
          resourceType: "broadcasts",
          format: "xlsx",
          status: "Pending",
          rowsWritten: 0,
          attempts: 0,
          fileName: "",
          fileSize: 0,
          error: "",
          createdAt: "2026-10-10T00:00:00Z",
        },
        hasError: false,
        errors: [],
      });
    }) as typeof fetch;

    const result = await createBroadcastExport({
      jobId: " 42 ",
      status: "Completed",
      isScheduled: false,
      createdAtFrom: "2026-10-01T00:00:00.000Z",
      createdAtTo: "2026-10-10T23:59:59.999Z",
    }, "xlsx");

    expect(result.id).toBe("77");
    expect(JSON.parse(requestBody)).toEqual({
      format: "xlsx",
      jobId: "42",
      status: "Completed",
      isScheduled: false,
      createdAtFrom: "2026-10-01T00:00:00.000Z",
      createdAtTo: "2026-10-10T23:59:59.999Z",
    });
  });

  test("creates an email broadcast with recipients and preserves the job ID as text", async () => {
    const requests: Array<{ url: string; method?: string; body?: string }> = [];
    globalThis.fetch = (async (input, init) => {
      requests.push({
        url: String(input),
        method: init?.method,
        body: typeof init?.body === "string" ? init.body : undefined,
      });
      return Response.json({ data: job(42), hasError: false, errors: [] });
    }) as typeof fetch;
    const payload: CreateBroadcastPayload = {
      channel: "email",
      subject: "Hello {{ recipient.email }}",
      content: "<p>Hello</p>",
      scheduledAt: "2026-10-05T02:30:00.000Z",
      recipients: [
        { subscriberId: 7, address: "reader@example.com" },
        { subscriberId: 0, address: "manual@example.com" },
      ],
    };

    const created = await createBroadcast(payload);

    expect(created.id).toBe("42");
    expect(created.scheduledAt).toBe("2026-10-05T02:30:00Z");
    expect(requests).toEqual([{
      url: BROADCASTS_PATH,
      method: "POST",
      body: JSON.stringify(payload),
    }]);
  });

  test("previews through the backend Liquid renderer", async () => {
    globalThis.fetch = (async (input, init) => {
      expect(String(input)).toBe(BROADCAST_PREVIEW_PATH);
      expect(init?.method).toBe("POST");
      return Response.json({
        data: { subject: "Hello reader@example.com", content: "<p>Rendered</p>" },
        hasError: false,
        errors: [],
      });
    }) as typeof fetch;

    const preview = await previewBroadcast({
      channel: "email",
      subject: "Hello {{ recipient.email }}",
      content: "<p>Rendered</p>",
      recipientAddress: "reader@example.com",
    });

    expect(preview.subject).toBe("Hello reader@example.com");
  });

  test("loads the generic jobs endpoint for manual refresh", async () => {
    globalThis.fetch = (async (input) => {
      expect(String(input)).toBe("/api/jobs/job%2F42");
      return Response.json({ data: job("job/42"), hasError: false, errors: [] });
    }) as typeof fetch;

    expect((await getBroadcastJob("job/42")).id).toBe("job/42");
  });

  test("applies realtime progress messages without another HTTP request", () => {
    const current = job("42");
    const updated = applyBroadcastJobSocketMessage(current, {
      type: "broadcast-job-changed",
      jobId: "42",
      status: "Processing",
      channel: "telegram",
      rowsWritten: 3,
      attempts: 1,
      resultJson: JSON.stringify({ total: 5, succeeded: 3, failed: 0, failures: [] }),
      startedAt: "2026-10-10T01:00:00Z",
    });

    expect(updated.status).toBe("Processing");
    expect(updated.format).toBe("telegram");
    expect(updated.rowsWritten).toBe(3);
    expect(updated.attempts).toBe(1);
    expect(updated.startedAt).toBe("2026-10-10T01:00:00Z");
  });

  test("lists and loads broadcast details while normalizing 64-bit IDs", async () => {
    const calls: string[] = [];
    globalThis.fetch = (async (input) => {
      const url = String(input);
      calls.push(url);
      const broadcast = {
        id: 9001,
        channel: "email",
        subject: "Scheduled newsletter",
        recipientCount: 2,
        requestedBy: 7,
        status: "Pending",
        rowsWritten: 0,
        attempts: 0,
        error: "",
        resultJson: "",
        scheduledAt: "2026-10-06T02:30:00Z",
        createdAt: "2026-10-05T02:00:00Z",
        succeeded: 0,
        failed: 0,
      };
      if (url.includes("/9001")) {
        return Response.json({
          data: {
            broadcast,
            content: "<p>Hello</p>",
            recipients: [{ subscriberId: 1, address: "reader@example.com" }],
          },
          hasError: false,
          errors: [],
        });
      }
      return Response.json({
        data: { broadcasts: [broadcast], before: "", after: "next" },
        hasError: false,
        errors: [],
      });
    }) as typeof fetch;

    const catalog = await listBroadcasts({
      limit: 20,
      status: "Pending",
      isScheduled: true,
    });
    const detail = await getBroadcastDetail("9001");

    expect(catalog.broadcasts[0]?.id).toBe("9001");
    expect(catalog.after).toBe("next");
    expect(detail.broadcast.id).toBe("9001");
    expect(detail).not.toHaveProperty("trackingId");
    expect(detail.recipients[0]?.address).toBe("reader@example.com");
    expect(calls).toEqual([
      `${BROADCASTS_PATH}?limit=20&status=Pending&isScheduled=true`,
      `${BROADCASTS_PATH}/9001`,
    ]);
  });

  test("parses both camelCase and legacy PascalCase result JSON", () => {
    expect(parseBroadcastJobResult(JSON.stringify({
      total: 2,
      succeeded: 1,
      failed: 1,
      failures: [{ address: "failed@example.com", error: "Delivery failed." }],
    }))).toEqual({
      total: 2,
      succeeded: 1,
      failed: 1,
      failures: [{ address: "failed@example.com", error: "Delivery failed." }],
    });
    expect(parseBroadcastJobResult(JSON.stringify({
      Total: 1,
      Succeeded: 1,
      Failed: 0,
      Failures: [],
    }))).toEqual({ total: 1, succeeded: 1, failed: 0, failures: [] });
    expect(parseBroadcastJobResult("not-json")).toBeNull();
  });
});
