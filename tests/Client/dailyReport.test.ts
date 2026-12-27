import { describe, expect, test } from "bun:test";
import { dailyColumns, dailyCsv, dailyRows, periodChange, transferSummary } from "../../src/Client/libs/dailyReport";

describe("daily reports", () => {
  test("counts incomplete imports and failed exports by UTC creation date", () => {
    const counts = transferSummary([
      { kind: "import", status: "warning", createdAt: "2026-12-01T00:00:00Z" },
      { kind: "import", status: "success", createdAt: "2026-11-30T23:59:59Z" },
      { kind: "export", status: "error", createdAt: "2026-12-07T10:00:00Z" },
      { kind: "export", status: "pending", createdAt: "2026-12-07T19:00:00Z" },
    ], 7, new Date("2026-12-07T12:00:00Z"));
    expect(counts.import.warning).toBe(1);
    expect(counts.import.success).toBe(0);
    expect(counts.export.error).toBe(1);
    expect(counts.export.pending).toBe(0);
  });
  test("joins by date and distinguishes omitted protobuf zeroes from missing source days", () => {
    const columns = [
      ...dailyColumns([{ date: "2026-12-02", views: 2 }, { date: "2026-12-01" }], { views: "Views" }),
      ...dailyColumns([{ date: "2026-12-02", count: 1 }], { count: "Uploads" }),
    ];
    expect(dailyRows(columns)).toEqual([
      { date: "2026-12-01", values: [0, undefined] },
      { date: "2026-12-02", values: [2, 1] },
    ]);
    expect(dailyCsv("Date", columns)).toBe('\uFEFF"Date","Views","Uploads"\r\n2026-12-01,0,\r\n2026-12-02,2,1');
  });

  test("exports only explicitly selected metrics for all 90 days", () => {
    const days = Array.from({length: 90}, (_, index) => ({
      date: new Date(Date.UTC(2026, 0, index + 1)).toISOString().slice(0, 10),
      viewCount: index,
      commentCount: 999,
    }));
    const csv = dailyCsv("Ngày", dailyColumns(days, { viewCount: 'Lượt "xem", UTC' }));
    expect(csv.split("\r\n")).toHaveLength(91);
    expect(csv).toStartWith('\uFEFF"Ngày","Lượt ""xem"", UTC"');
    expect(csv).not.toContain("999");
    expect(dailyColumns(days, {})).toEqual([]);
  });

  test("reports an absolute change when the prior baseline is zero", () => {
    expect(periodChange(0, 0)).toBe("0");
    expect(periodChange(3, 0)).toBe("+3");
    expect(periodChange(1, 4)).toBe("-75.0%");
    expect(periodChange(3, 2)).toBe("+50.0%");
  });
});
