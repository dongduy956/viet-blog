"use client";

import Link from "next/link";
import { useState, type ReactNode } from "react";
import { Button, Segmented } from "antd";
import {
  CheckCircleFilled,
  CloseCircleFilled,
  DownloadOutlined,
  ExclamationCircleFilled,
  InfoCircleFilled,
  ReloadOutlined,
  RightOutlined,
} from "@ant-design/icons";
import { AdminEmptyState, AdminPageHeader, AdminStatusBadge, type AdminStatusTone } from "@/components/admin/ui";
import { FilterSelect } from "@/components/public/FilterSelect";
import { useLanguage } from "@/contexts/LanguageContext";
import { REPORT_DAYS, useReportDays } from "@/hooks/useReportDays";
import { formatNumber, sumDays, type ReportTone, type Verdict } from "@/libs/adminReports";
import { downloadDailyCsv, type DailyColumn } from "@/libs/dailyReport";
import type { Locale } from "@/locales/dictionary";
import { DashboardSection, TrendChart, type TrendSeries } from "./DashboardPrimitives";

export interface ReportSource {
  data?: unknown;
  error?: unknown;
  isValidating: boolean;
  mutate: () => Promise<unknown>;
}

export const isWaiting = (source: ReportSource) => !source.data && !source.error;

const TONES: Record<ReportTone, {
  box: string;
  ink: string;
  Icon: typeof CheckCircleFilled;
  badge: AdminStatusTone;
  vi: string;
  en: string;
}> = {
  good: {
    box: "border-emerald-300/60 bg-emerald-50 text-emerald-900 dark:border-emerald-800 dark:bg-emerald-950/40 dark:text-emerald-200",
    ink: "text-emerald-600! dark:text-emerald-400!",
    Icon: CheckCircleFilled, badge: "success", vi: "Ổn", en: "Good",
  },
  info: {
    box: "border-(--border-subtle) bg-(--surface-muted) text-foreground",
    ink: "text-text-secondary!",
    Icon: InfoCircleFilled, badge: "neutral", vi: "Chưa có gì mới", en: "Nothing new",
  },
  warning: {
    box: "border-amber-300/60 bg-amber-50 text-amber-900 dark:border-amber-800 dark:bg-amber-950/40 dark:text-amber-200",
    ink: "text-amber-600! dark:text-amber-400!",
    Icon: ExclamationCircleFilled, badge: "warning", vi: "Cần xem", en: "Take a look",
  },
  bad: {
    box: "border-rose-300/60 bg-rose-50 text-rose-900 dark:border-rose-800 dark:bg-rose-950/40 dark:text-rose-200",
    ink: "text-rose-600! dark:text-rose-400!",
    Icon: CloseCircleFilled, badge: "danger", vi: "Có lỗi", en: "Problem",
  },
};

export function ToneIcon({ tone }: { tone: ReportTone }) {
  const { Icon, ink } = TONES[tone];
  return <Icon aria-hidden className={`text-lg ${ink}`} />;
}

export function VerdictBanner({ tone, text, action }: Verdict & { action?: ReactNode }) {
  const { box, Icon } = TONES[tone];
  return (
    <div className={`flex min-h-14 flex-wrap items-center gap-x-4 gap-y-2 rounded-2xl border px-4 py-3.5 ${box}`}>
      <Icon aria-hidden className="text-lg" />
      <p className="m-0 min-w-0 flex-1 basis-56 text-[15px] leading-relaxed font-semibold">{text}</p>
      {action}
    </div>
  );
}

export function VerdictBadge({ tone, locale }: { tone: ReportTone; locale: Locale }) {
  return <AdminStatusBadge tone={TONES[tone].badge} label={TONES[tone][locale]} />;
}

export function SectionLink({ href, children }: { href: string; children: ReactNode }) {
  return <Link href={href} className="inline-flex min-h-11 items-center gap-1.5 text-sm font-semibold text-primary-ink! hover:underline sm:min-h-9">
    {children}<RightOutlined aria-hidden className="text-xs" />
  </Link>;
}

export function refreshSources(sources: ReportSource[]) {
  for (const source of sources) void source.mutate().catch(() => undefined);
}

export function ReportActions({ sources, period = true, children }: {
  sources: ReportSource[];
  period?: boolean;
  children?: ReactNode;
}) {
  const { locale, dict } = useLanguage();
  const [days, setDays] = useReportDays();
  const text = (vi: string, en: string) => (locale === "vi" ? vi : en);
  const refreshing = sources.some(source => source.isValidating);
  return (
    <>
      {period && (
        <div className="max-sm:min-w-37 max-sm:flex-1">
          <FilterSelect label={text("Khoảng thời gian", "Period")} value={String(days)}
            onChange={value => setDays(Number(value))} className="w-full sm:w-44"
            options={REPORT_DAYS.map(option => ({
              value: String(option), label: text(`${option} ngày gần nhất`, `Last ${option} days`),
            }))} />
        </div>
      )}
      {sources.length > 0 && (
        <Button icon={<ReloadOutlined spin={refreshing} />} disabled={refreshing} onClick={() => refreshSources(sources)}>
          {dict.admin.refresh}
        </Button>
      )}
      {children}
    </>
  );
}

/** One line per day, with a switch when there are two, and the same figures as a table for people who cannot use the chart. */
export function ReportChart<T extends { date: string }>({ title, points = [], series }: {
  title: string;
  points: T[] | undefined;
  series: TrendSeries[];
}) {
  const { locale } = useLanguage();
  const [days] = useReportDays();
  const [selected, setSelected] = useState(series[0].key);
  const line = series.find(item => item.key === selected) ?? series[0];
  const text = (vi: string, en: string) => (locale === "vi" ? vi : en);
  const empty = sumDays(points, line.key as keyof T) === 0;
  const dates = new Intl.DateTimeFormat(locale, { day: "2-digit", month: "2-digit", year: "numeric", timeZone: "UTC" });
  return (
    <DashboardSection title={title} action={series.length > 1 && (
      <Segmented value={line.key} onChange={setSelected} options={series.map(({ key, label }) => ({ value: key, label }))} />
    )}>
      <TrendChart points={empty ? [] : points} series={[line]} locale={locale} dateSuffix="" picker={false}
        emptyText={text("Chưa có số liệu trong thời gian này.", "Nothing recorded in this period.")
          + (days < 90 ? text(" Hãy thử chọn nhiều ngày hơn.", " Try a longer period.") : "")} />
      {points.length > 0 && (
        <details className="mt-12 border-t border-(--border-subtle) pt-1">
          <summary className="min-h-11 cursor-pointer py-3 text-sm font-semibold text-primary-ink">
            {text("Xem số liệu từng ngày", "Show daily figures")}
          </summary>
          <div tabIndex={0} role="region" aria-label={title} className="max-h-80 overflow-auto">
            <table className="w-full text-sm tabular-nums">
              <thead className="sticky top-0 bg-(--surface-card) text-[13px] text-text-secondary">
                <tr>
                  <th scope="col" className="py-2 text-left font-medium">{text("Ngày", "Date")}</th>
                  {series.map(item => <th key={item.key} scope="col" className="py-2 pl-4 text-right font-medium">{item.label}</th>)}
                </tr>
              </thead>
              <tbody>
                {[...points].reverse().map(point => (
                  <tr key={point.date} className="border-t border-(--border-subtle)">
                    <th scope="row" className="py-2 text-left font-normal">{dates.format(new Date(point.date))}</th>
                    {series.map(item => <td key={item.key} className="py-2 pl-4 text-right">{formatNumber(Number(point[item.key as keyof T] ?? 0), locale)}</td>)}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </details>
      )}
    </DashboardSection>
  );
}

export interface ReportPageProps {
  title: string;
  /** The one question this report answers. */
  question: string;
  sources: ReportSource[];
  verdict: Verdict | undefined;
  /** False for reports that describe this moment instead of a period. */
  period?: boolean;
  csv?: { filename: string; columns: DailyColumn[] };
  /** Show what did load when another part failed. */
  partial?: boolean;
  children: ReactNode;
}

export function ReportPage({ title, question, sources, verdict, period = true, csv, partial, children }: ReportPageProps) {
  const { locale, dict } = useLanguage();
  const text = (vi: string, en: string) => (locale === "vi" ? vi : en);
  const missing = sources.filter(source => !source.data);
  const waiting = sources.some(isWaiting);
  const failed = missing.length > 0 && (!partial || missing.length === sources.length);
  const retry = <Button onClick={() => refreshSources(sources)}>{dict.common.retry}</Button>;

  return (
    <div className="min-w-0 space-y-5 pb-8 text-foreground sm:space-y-6">
      <AdminPageHeader title={title} subtitle={question} actions={
        <ReportActions sources={sources} period={period}>
          {csv && <Button icon={<DownloadOutlined />} disabled={waiting || failed || !csv.columns.length}
            onClick={() => downloadDailyCsv(text("Ngày", "Date"), csv.columns, csv.filename)}>
            {text("Tải CSV", "Download CSV")}
          </Button>}
        </ReportActions>
      } />
      {waiting ? (
        <div aria-busy="true" aria-label={dict.common.loading} className="space-y-5 motion-safe:animate-pulse">
          <div className="h-14 rounded-2xl bg-(--surface-muted)" />
          <div className="grid grid-cols-2 gap-3 sm:gap-4 xl:grid-cols-4">
            {[0, 1, 2, 3].map(index => <div key={index} className="h-32 rounded-2xl bg-(--surface-muted)" />)}
          </div>
          <div className="h-72 rounded-2xl bg-(--surface-muted)" />
        </div>
      ) : failed ? (
        <div role="alert" className="rounded-2xl border border-(--border-subtle) bg-(--surface-card)">
          <AdminEmptyState icon={<ExclamationCircleFilled />} title={text("Chưa tải được số liệu", "The figures could not be loaded")}
            description={text("Hãy thử lại sau ít phút.", "Please try again in a few minutes.")} action={retry} />
        </div>
      ) : (
        <>
          {sources.some(source => source.error) && (
            <div role="alert">
              <VerdictBanner tone="warning" action={retry} text={missing.length
                ? text("Một phần số liệu chưa tải được.", "Some figures could not be loaded.")
                : text("Chưa cập nhật được, đây là số liệu lần tải trước.", "The update failed. These are the earlier figures.")} />
            </div>
          )}
          {verdict && <VerdictBanner {...verdict} />}
          {children}
          {period && <p className="m-0 text-[13px] text-text-secondary">
            {text("Ngày tính theo giờ Việt Nam, gồm cả hôm nay.", "Days follow Vietnam time and include today.")}
          </p>}
        </>
      )}
    </div>
  );
}
