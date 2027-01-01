"use client";

import Link from "next/link";
import { useId, useState, type ReactNode } from "react";
import { ArrowDownOutlined, ArrowUpOutlined, ExclamationCircleFilled } from "@ant-design/icons";

function formatCompactNumber(value: number, locale: string) {
  return new Intl.NumberFormat(locale === "vi" ? "vi-VN" : "en-US", {
    notation: value >= 10_000 ? "compact" : "standard",
    maximumFractionDigits: value >= 10_000 ? 1 : 0,
  }).format(value);
}

export interface StatCardProps {
  label: string;
  /** Undefined while loading, null when the figure could not be loaded. */
  value: string | null | undefined;
  note?: string;
  /** Above zero points up, below zero points down. The colour stays neutral, because more is not always better. */
  trend?: number;
  /** Marks a figure that someone should act on. */
  alert?: boolean;
  href?: string;
}

export function StatCard({ label, value, note, trend = 0, alert, href }: StatCardProps) {
  const card = (
    <div className={`flex h-full min-w-0 flex-col rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-4 shadow-2xs sm:p-5 ${href ? "transition-colors hover:border-primary/50" : ""}`}>
      <span className="flex items-center gap-1.5 text-[13px] leading-snug font-medium text-text-secondary sm:text-sm">
        {alert && <ExclamationCircleFilled aria-hidden className="text-amber-600! dark:text-amber-400!" />}
        {label}
      </span>
      {value === undefined ? (
        <div className="mt-3 space-y-2.5 motion-safe:animate-pulse">
          <div className="h-8 w-24 rounded-lg bg-(--surface-muted)" />
          <div className="h-4 w-3/4 rounded-lg bg-(--surface-muted)" />
        </div>
      ) : (
        <>
          <strong className="mt-2 text-2xl leading-tight font-bold tracking-tight wrap-anywhere text-foreground tabular-nums sm:text-[30px]">
            {value ?? "—"}
          </strong>
          {note && value !== null && (
            <span className="mt-1.5 text-[13px] leading-relaxed text-text-secondary">
              {trend > 0 && <ArrowUpOutlined aria-hidden className="mr-1 text-[11px]" />}
              {trend < 0 && <ArrowDownOutlined aria-hidden className="mr-1 text-[11px]" />}
              {note}
            </span>
          )}
        </>
      )}
    </div>
  );
  return href ? (
    <Link href={href} className="block min-w-0 rounded-2xl text-inherit! focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-ink">
      {card}
    </Link>
  ) : card;
}

export function StatGrid({ children }: { children: ReactNode }) {
  return <div className="grid min-w-0 grid-cols-2 gap-3 sm:gap-4 xl:grid-cols-[repeat(auto-fit,minmax(200px,1fr))]">{children}</div>;
}

export interface DashboardSectionProps {
  title: string;
  description?: string;
  action?: ReactNode;
  children: ReactNode;
}

export function DashboardSection({ title, description, action, children }: DashboardSectionProps) {
  return (
    <section className="min-w-0 rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-4 shadow-2xs sm:p-6">
      <div className="mb-5 flex flex-wrap items-start justify-between gap-x-4 gap-y-3">
        <div className="min-w-0">
          <h2 className="m-0 text-lg leading-snug font-bold tracking-tight text-foreground">{title}</h2>
          {description && <p className="m-0 mt-1 max-w-2xl text-[13px] leading-relaxed text-text-secondary">{description}</p>}
        </div>
        {action}
      </div>
      {children}
    </section>
  );
}

export interface TrendSeries {
  key: string;
  label: string;
  color: string;
}

export interface TrendChartProps<T extends { date: string }> {
  points: T[];
  series: TrendSeries[];
  locale: string;
  emptyText: string;
  /** Written after each date, because the days of some reports follow another clock. */
  dateSuffix?: string;
  /** Buttons with the totals that choose the line to draw. */
  picker?: boolean;
}

export function TrendChart<T extends { date: string }>({
  points, series, locale, emptyText, dateSuffix = " UTC", picker = true,
}: TrendChartProps<T>) {
  const [selected, setSelected] = useState("");
  const [cursor, setCursor] = useState<number | null>(null);
  const gradient = useId();
  const active = series.find(item => item.key === selected) ?? series[0];
  if (!points.length || !active) {
    return (
      <div className="grid min-h-52 place-items-center rounded-xl border border-dashed border-(--border-subtle) bg-(--surface-muted) px-4 text-center text-sm text-text-secondary">
        {emptyText}
      </div>
    );
  }

  const format = new Intl.NumberFormat(locale);
  const dates = new Intl.DateTimeFormat(locale, { day: "2-digit", month: "2-digit", timeZone: "UTC" });
  const date = (index: number) => dates.format(new Date(points[index].date));
  const read = (point: T, key: string) => Number((point as Record<string, unknown>)[key] ?? 0);
  const values = points.map(point => read(point, active.key));
  const last = values.length - 1;
  const maximum = Math.max(1, ...values);
  const magnitude = 10 ** Math.max(0, Math.floor(Math.log10(maximum / 4)));
  const scale = Math.ceil(maximum / 4 / magnitude) * magnitude * 4;
  const x = (i: number) => last ? i * 100 / last : 50;
  const y = (i: number) => 100 - values[i] * 100 / scale;
  const line = values.map((_, index) => `${x(index)},${y(index)}`).join(" ");
  const ticks = Array.from({ length: Math.min(5, points.length) }, (_, i) => Math.round(i * last / Math.max(1, Math.min(4, last))));
  const index = Math.min(cursor ?? last, last);
  const color = active.color;

  return (
    <div>
      {picker && <div className={`mb-7 flex gap-1.5 sm:gap-2 ${series.length > 3 ? "flex-wrap" : ""}`}>
        {series.map(item => (
          <button type="button" key={item.key} aria-pressed={item === active}
            onClick={() => { setSelected(item.key); setCursor(null); }}
            className="flex min-h-14 min-w-0 flex-1 basis-28 cursor-pointer flex-col items-start justify-between gap-0.5 rounded-xl border border-(--border-subtle) px-2 py-2 text-left text-text-secondary transition-colors hover:border-primary/40 aria-pressed:border-primary/30 aria-pressed:bg-(--primary-light) sm:px-3">
            <span className="flex items-center gap-1.5 text-xs leading-snug font-medium sm:gap-2 sm:text-[13px]">
              <span aria-hidden className="size-2 shrink-0 rounded-full" style={{ backgroundColor: item.color }} />{item.label}
            </span>
            <strong className="text-base font-bold wrap-anywhere text-foreground tabular-nums sm:text-lg">
              {format.format(points.reduce((sum, point) => sum + read(point, item.key), 0))}
            </strong>
          </button>
        ))}
      </div>}
      <div className="relative mr-2 mb-9 ml-10 h-44 sm:ml-11 has-focus-visible:outline-2 has-focus-visible:outline-offset-4 has-focus-visible:outline-primary-ink sm:h-48">
        {[0, 1, 2, 3, 4].map(tick => (
          <div key={tick} className="absolute inset-x-0 border-t border-dashed border-(--border-subtle)" style={{ top: tick * 25 + "%" }}>
            <span className="absolute right-full -translate-y-1/2 pr-2 text-xs text-text-secondary tabular-nums">
              {formatCompactNumber((4 - tick) * scale / 4, locale)}
            </span>
          </div>
        ))}
        <svg aria-hidden viewBox="0 0 100 100" preserveAspectRatio="none" className="absolute inset-0 h-full w-full overflow-visible" style={{ color }}>
          <defs>
            <linearGradient id={gradient} x1="0" y1="0" x2="0" y2="1">
              <stop offset="0%" stopColor="currentColor" stopOpacity=".22" />
              <stop offset="100%" stopColor="currentColor" stopOpacity=".015" />
            </linearGradient>
          </defs>
          <polygon points={`0,100 ${line} 100,100`} fill={`url(#${gradient})`} />
          <polyline points={line} fill="none" stroke="currentColor" strokeWidth="2.5" strokeLinejoin="round" strokeLinecap="round" vectorEffect="non-scaling-stroke" />
        </svg>
        {ticks.map(i => (
          <span key={i} className="absolute top-full mt-3 text-xs whitespace-nowrap text-text-secondary tabular-nums"
            style={{ left: x(i) + "%", transform: `translateX(-${x(i)}%)` }}>
            {date(i)}
          </span>
        ))}
        {cursor !== null && (
          <>
            <div aria-hidden className="absolute inset-y-0 border-l border-dashed border-slate-400" style={{ left: x(index) + "%" }} />
            <div aria-hidden className="pointer-events-none absolute z-10 w-max max-w-full rounded-xl border border-(--border-subtle) bg-(--surface-card) p-3 text-xs shadow-lg"
              style={{ [y(index) < 50 ? "bottom" : "top"]: 0, left: x(index) + "%", transform: `translateX(-${x(index)}%)` }}>
              <strong>{date(index)}{dateSuffix}</strong>
              {series.map(item => <div key={item.key} className="mt-1 flex flex-wrap justify-between gap-x-3">
                <span>{item.label}</span><strong>{format.format(read(points[index], item.key))}</strong>
              </div>)}
            </div>
          </>
        )}
        <span aria-hidden className="pointer-events-none absolute size-3 -translate-x-1/2 -translate-y-1/2 rounded-full border-2 border-(--surface-card) shadow-sm"
          style={{ left: x(index) + "%", top: y(index) + "%", backgroundColor: color }} />
        <input type="range" min={0} max={last} step={1} value={index}
          aria-label={active.label} aria-valuetext={`${date(index)}${dateSuffix}, ${format.format(values[index])} ${active.label}`}
          onChange={event => setCursor(Number(event.target.value))}
          onPointerMove={event => {
            if (event.pointerType !== "mouse") return;
            const bounds = event.currentTarget.getBoundingClientRect();
            setCursor(Math.max(0, Math.min(last, Math.round((event.clientX - bounds.left) / bounds.width * last))));
          }}
          onPointerLeave={event => { if (event.pointerType === "mouse") setCursor(null); }}
          onFocus={() => setCursor(index)} onBlur={() => setCursor(null)}
          onKeyDown={event => { if (event.key === "Escape") setCursor(null); }}
          className="absolute inset-0 h-full w-full cursor-crosshair opacity-0" />
      </div>
    </div>
  );
}
