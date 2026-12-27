"use client";

import Link from "next/link";
import { useId, useState, type ReactNode } from "react";
import { ArrowRightOutlined } from "@ant-design/icons";

export type Tone = "teal" | "blue" | "amber" | "rose" | "slate";

export const toneClasses: Record<
  Tone,
  {
    icon: string;
    badge: string;
    borderHover: string;
  }
> = {
  teal: {
    icon: "border-[#235c52]/20 bg-[#eef5f3] text-[#235c52] dark:border-[#34d399]/25 dark:bg-[#2a6f63]/20 dark:text-[#34d399]",
    badge:
      "border-emerald-200/80 bg-emerald-50/90 text-[#235c52] dark:border-emerald-800/60 dark:bg-emerald-950/50 dark:text-[#34d399]",
    borderHover: "hover:border-[#235c52] dark:hover:border-[#34d399]",
  },
  blue: {
    icon: "border-sky-200/80 bg-sky-50 text-sky-700 dark:border-sky-800/60 dark:bg-sky-950/40 dark:text-sky-300",
    badge:
      "border-sky-200/80 bg-sky-50 text-sky-700 dark:border-sky-800/60 dark:bg-sky-950/40 dark:text-sky-300",
    borderHover: "hover:border-sky-500/70 dark:hover:border-sky-400/70",
  },
  amber: {
    icon: "border-amber-200/80 bg-amber-50 text-amber-700 dark:border-amber-800/60 dark:bg-amber-950/40 dark:text-amber-300",
    badge:
      "border-amber-200/80 bg-amber-50 text-amber-800 dark:border-amber-800/60 dark:bg-amber-950/40 dark:text-amber-300",
    borderHover: "hover:border-amber-500/70 dark:hover:border-amber-400/70",
  },
  rose: {
    icon: "border-rose-200/80 bg-rose-50 text-rose-700 dark:border-rose-800/60 dark:bg-rose-950/40 dark:text-rose-300",
    badge:
      "border-rose-200/80 bg-rose-50 text-rose-700 dark:border-rose-800/60 dark:bg-rose-950/40 dark:text-rose-300",
    borderHover: "hover:border-rose-500/70 dark:hover:border-rose-400/70",
  },
  slate: {
    icon: "border-[var(--border-subtle)] bg-[var(--surface-muted)] text-[var(--text-secondary)]",
    badge:
      "border-[var(--border-subtle)] bg-[var(--surface-muted)] text-[var(--text-secondary)]",
    borderHover: "hover:border-slate-400 dark:hover:border-slate-500",
  },
};

export function formatCompactNumber(value: number, locale: string) {
  return new Intl.NumberFormat(locale === "vi" ? "vi-VN" : "en-US", {
    notation: value >= 10_000 ? "compact" : "standard",
    maximumFractionDigits: value >= 10_000 ? 1 : 0,
  }).format(value);
}

export function formatBytes(value: number, locale: string) {
  if (value <= 0) return "0 B";
  const units = ["B", "KB", "MB", "GB", "TB"];
  const exponent = Math.min(Math.floor(Math.log(value) / Math.log(1024)), units.length - 1);
  const amount = value / 1024 ** exponent;
  return `${new Intl.NumberFormat(locale === "vi" ? "vi-VN" : "en-US", {
    maximumFractionDigits: amount >= 10 ? 1 : 2,
  }).format(amount)} ${units[exponent]}`;
}

export function formatPercent(value: number) {
  return `${Math.max(0, Math.min(100, value)).toFixed(value >= 10 ? 0 : 1)}%`;
}

export interface DashboardStatCardProps {
  label: string;
  value: ReactNode;
  description: string;
  icon: ReactNode;
  tone?: Tone;
  href?: string;
  badge?: string;
  loading?: boolean;
  unavailable?: string;
}

export function DashboardStatCard({
  label, value, description, icon, tone = "teal", href, badge, loading, unavailable,
}: DashboardStatCardProps) {
  const style = toneClasses[tone];
  const card = (
    <div className={`group flex h-full min-w-0 flex-col rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-3 shadow-2xs transition-[border-color,box-shadow] sm:p-5 ${href ? style.borderHover + " hover:shadow-md" : ""}`}>
      <div className="flex items-center gap-1.5 sm:gap-2.5">
        <span className={`grid size-7 shrink-0 place-items-center rounded-lg text-sm sm:size-9 sm:rounded-xl sm:text-lg ${style.icon}`}>{icon}</span>
        <span className="min-w-0 text-[13px] leading-snug sm:text-sm font-semibold text-text-secondary">{label}</span>
        {href && <ArrowRightOutlined aria-hidden className="ml-auto -rotate-45 max-sm:hidden! text-xs text-text-secondary opacity-60 group-hover:opacity-100" />}
      </div>
      {loading ? (
        <div className="mt-4 space-y-3 motion-safe:animate-pulse">
          <div className="h-8 w-24 rounded-lg bg-(--surface-muted)" />
          <div className="h-4 w-3/4 rounded-lg bg-(--surface-muted)" />
        </div>
      ) : (
        <>
          <div className="mt-3 flex flex-wrap items-center gap-x-3 gap-y-1.5">
            <strong className="text-2xl leading-tight font-bold tracking-tight wrap-anywhere text-foreground tabular-nums sm:text-[30px]">
              {unavailable ? "—" : value}
            </strong>
            {!!badge && !unavailable && <span className={`rounded-full px-2 py-1 text-xs font-semibold tabular-nums max-sm:sr-only ${style.badge}`}>{badge}</span>}
          </div>
          <p className="mt-2 text-xs leading-relaxed text-text-secondary sm:text-[13px]">{unavailable || description}</p>
        </>
      )}
    </div>
  );
  return href ? (
    <Link href={href} className="block min-w-0 rounded-2xl text-inherit! max-xl:only:col-span-2 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-ink">
      {card}
    </Link>
  ) : card;
}

export interface DashboardSectionProps {
  eyebrow?: string;
  title: string;
  description?: string;
  action?: ReactNode;
  children: ReactNode;
  className?: string;
}

export function DashboardSection({
  eyebrow,
  title,
  description,
  action,
  children,
  className = "",
}: DashboardSectionProps) {
  return (
    <section
      className={`min-w-0 rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-4 shadow-2xs sm:p-6 ${className}`}
    >
      <div className="mb-5 flex flex-col justify-between gap-3 sm:flex-row sm:items-start">
        <div className="min-w-0">
          {eyebrow && (
            <div className="text-[11px] font-semibold uppercase tracking-wider text-[#235c52] dark:text-[#34d399]">
              {eyebrow}
            </div>
          )}
          <h2
            className={`m-0 text-lg leading-snug font-bold tracking-tight text-[var(--foreground)] ${
              eyebrow ? "mt-1" : ""
            }`}
          >
            {title}
          </h2>
          {description && (
            <p className="m-0 mt-1 max-w-2xl text-[13px] leading-relaxed text-[var(--text-secondary)]">
              {description}
            </p>
          )}
        </div>
        {action && <div className="shrink-0">{action}</div>}
      </div>
      {children}
    </section>
  );
}

export interface MetricBarProps {
  label: string;
  value: number;
  total: number;
  displayValue?: string;
  color?: string;
  icon?: ReactNode;
}

export function MetricBar({
  label,
  value,
  total,
  displayValue,
  color = "bg-[#235c52] dark:bg-[#34d399]",
  icon,
}: MetricBarProps) {
  const percent = total > 0 ? Math.min(100, (value / total) * 100) : 0;
  return (
    <div>
      <div className="mb-1.5 flex items-center justify-between gap-3 text-xs">
        <span className="flex items-center gap-1.5 truncate font-medium text-[var(--foreground)]">
          {icon && <span className="text-[var(--text-secondary)]">{icon}</span>}
          {label}
        </span>
        <div className="flex items-center gap-2 shrink-0">
          <span className="font-semibold tabular-nums text-[var(--foreground)]">
            {displayValue ?? value.toLocaleString()}
          </span>
          <span className="rounded-md bg-[var(--surface-muted)] px-1.5 py-0.5 text-[11px] font-medium tabular-nums text-[var(--text-secondary)]">
            {formatPercent(percent)}
          </span>
        </div>
      </div>
      <div className="h-1.5 overflow-hidden rounded-full bg-[var(--surface-muted)]">
        <div
          className={`h-full rounded-full transition-all duration-500 ease-out ${color}`}
          style={{ width: `${percent}%` }}
        />
      </div>
    </div>
  );
}

export interface TrendSeries {
  key: string;
  label: string;
  color: string;
  hint?: string;
}

export interface TrendChartProps<T extends { date: string }> {
  points: T[];
  series: TrendSeries[];
  locale: string;
  emptyText: string;
}

export function TrendChart<T extends { date: string }>({
  points, series, locale, emptyText,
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
      <div className={`mb-7 flex gap-1.5 sm:gap-2 ${series.length > 3 ? "flex-wrap" : ""}`}>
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
            {item.hint && <span className="hidden text-xs text-text-secondary sm:inline">{item.hint}</span>}
          </button>
        ))}
      </div>
      {active.hint && <p aria-live="polite" className="-mt-4 mb-6 text-xs text-text-secondary sm:hidden">{active.label} · {active.hint}</p>}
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
              <strong>{date(index)} UTC</strong>
              {series.map(item => <div key={item.key} className="mt-1 flex flex-wrap justify-between gap-x-3">
                <span>{item.label}</span><strong>{format.format(read(points[index], item.key))}</strong>
              </div>)}
            </div>
          </>
        )}
        <span aria-hidden className="pointer-events-none absolute size-3 -translate-x-1/2 -translate-y-1/2 rounded-full border-2 border-(--surface-card) shadow-sm"
          style={{ left: x(index) + "%", top: y(index) + "%", backgroundColor: color }} />
        <input type="range" min={0} max={last} step={1} value={index}
          aria-label={active.label} aria-valuetext={`${date(index)} UTC, ${format.format(values[index])} ${active.label}`}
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

export interface SourceStatusProps {
  label: string;
  loading: boolean;
  error?: unknown;
  enabled: boolean;
  healthyText: string;
  loadingText: string;
  unavailableText: string;
  restrictedText: string;
}

export function SourceStatus({
  label,
  loading,
  error,
  enabled,
  healthyText,
  loadingText,
  unavailableText,
  restrictedText,
}: SourceStatusProps) {
  const state = !enabled
    ? {
        text: restrictedText,
        badgeClass:
          "border-[var(--border-subtle)] bg-[var(--surface-muted)] text-[var(--text-secondary)]",
        dotClass: "bg-slate-400 dark:bg-slate-500",
      }
    : loading
    ? {
        text: loadingText,
        badgeClass:
          "border-amber-200/80 bg-amber-50/90 text-amber-800 dark:border-amber-800/60 dark:bg-amber-950/40 dark:text-amber-300",
        dotClass: "bg-amber-500 dark:bg-amber-400",
      }
    : error
    ? {
        text: unavailableText,
        badgeClass:
          "border-rose-200/80 bg-rose-50/90 text-rose-700 dark:border-rose-800/60 dark:bg-rose-950/40 dark:text-rose-300",
        dotClass: "bg-rose-500 dark:bg-rose-400",
      }
    : {
        text: healthyText,
        badgeClass:
          "border-emerald-200/80 bg-emerald-50/90 text-[#235c52] dark:border-emerald-800/60 dark:bg-emerald-950/50 dark:text-[#34d399]",
        dotClass: "bg-emerald-500 dark:bg-[#34d399]",
      };

  return (
    <div className="flex items-center justify-between gap-3 rounded-lg border border-[var(--border-subtle)] bg-[var(--surface-card)] px-3.5 py-2.5">
      <span className="min-w-0 truncate text-[13px] font-medium text-[var(--foreground)]">
        {label}
      </span>
      <span
        className={`inline-flex shrink-0 items-center gap-1.5 rounded-md border px-2 py-0.5 text-[11px] font-medium whitespace-nowrap ${state.badgeClass}`}
      >
        <span className={`h-1.5 w-1.5 shrink-0 rounded-full ${state.dotClass}`} />
        <span>{state.text}</span>
      </span>
    </div>
  );
}
