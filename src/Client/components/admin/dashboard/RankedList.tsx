import Link from "next/link";

export interface RankedItem {
  id: string | number;
  label: string;
  /** Decides how long the bar is. */
  amount: number | undefined;
  value: string;
  href?: string;
}

export function RankedList({ items, emptyText }: { items: RankedItem[]; emptyText: string }) {
  const largest = Math.max(1, ...items.map(item => item.amount ?? 0));
  if (!items.length) {
    return <p className="m-0 rounded-xl border border-dashed border-(--border-subtle) p-6 text-center text-sm text-text-secondary">{emptyText}</p>;
  }
  return (
    <ol className="m-0 list-none space-y-3 p-0">
      {items.map(item => (
        <li key={item.id}>
          <div className="flex items-baseline justify-between gap-4 text-sm">
            {item.href ? (
              <Link href={item.href} className="min-w-0 py-1 font-medium wrap-anywhere text-foreground! hover:underline">{item.label}</Link>
            ) : (
              <span className="min-w-0 py-1 font-medium wrap-anywhere text-foreground">{item.label}</span>
            )}
            <span className="shrink-0 text-[13px] text-text-secondary tabular-nums">{item.value}</span>
          </div>
          <div aria-hidden className="mt-0.5 h-1.5 overflow-hidden rounded-full bg-(--surface-muted)">
            <div className="h-full rounded-full bg-primary-ink" style={{ width: `${((item.amount ?? 0) / largest) * 100}%` }} />
          </div>
        </li>
      ))}
    </ol>
  );
}
