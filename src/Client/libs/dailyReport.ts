import type { SystemNotificationItem } from "@/services/systemNotifications";

export type DailyColumn = {
  label: string;
  values: Map<string, number>;
};

// Protobuf omits zero values. A missing date, in contrast, means the source has no data for that day.
export function dailyColumns<T extends { date: string }>(
  days: T[] | undefined,
  fields: Partial<Record<Exclude<keyof T, "date">, string>>,
): DailyColumn[] {
  if (!days?.length) return [];
  const columns: DailyColumn[] = [];
  for (const key of Object.keys(fields) as Array<Exclude<keyof T, "date">>) {
    const label = fields[key];
    if (label) columns.push({
      label,
      values: new Map(days.map(day => [day.date, Number(day[key] ?? 0)])),
    });
  }
  return columns;
}

export function transferSummary(
  jobs: Pick<SystemNotificationItem, "kind" | "createdAt" | "status">[],
  days: number,
  now = new Date(),
) {
  const start = Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate() + 1 - days);
  const counts = {
    import: { pending: 0, processing: 0, success: 0, warning: 0, error: 0 },
    export: { pending: 0, processing: 0, success: 0, warning: 0, error: 0 },
  };
  for (const job of jobs) {
    const time = Date.parse(job.createdAt);
    if (time >= start && time <= now.getTime()) counts[job.kind][job.status]++;
  }
  return counts;
}

export function dailyRows(columns: DailyColumn[]) {
  const dates = new Set(columns.flatMap(column => [...column.values.keys()]));
  return [...dates].sort().map(date => ({
    date,
    values: columns.map(column => column.values.get(date)),
  }));
}

export function dailyCsv(dateLabel: string, columns: DailyColumn[]) {
  const header = [dateLabel, ...columns.map(column => column.label)]
    .map(label => '"' + label.replaceAll('"', '""') + '"').join(",");
  const rows = dailyRows(columns).map(row => [row.date, ...row.values].join(","));
  return "\uFEFF" + [header, ...rows].join("\r\n");
}

export function periodChange(current: number, previous: number) {
  const delta = current - previous;
  if (previous === 0) return delta > 0 ? `+${delta}` : "0";
  return `${delta > 0 ? "+" : ""}${(delta / previous * 100).toFixed(1)}%`;
}
