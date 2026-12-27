"use client";

import { useState } from "react";
import Link from "next/link";
import { ArrowRightOutlined, BookOutlined, ClockCircleOutlined, ReadOutlined } from "@ant-design/icons";
import { DailyReport } from "@/components/common/DailyReport";
import { useLanguage } from "@/contexts/LanguageContext";
import { dailyColumns, periodChange } from "@/libs/dailyReport";
import type { ReaderDashboard } from "@/services/publicContentService";

const panel = "min-w-0 rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-5 shadow-2xs sm:p-6";

function ReadingChart({ data }: { data: ReaderDashboard }) {
  const { dict, locale } = useLanguage();
  const [metric, setMetric] = useState<"postCount" | "readingMinutes">("postCount");
  const [selected, setSelected] = useState<number>();
  const days = data.days ?? [];
  const values = days.map(day => day[metric] ?? 0);
  const max = Math.max(0, ...values);
  const last = days.length - 1;
  const current = Math.min(selected ?? last, last);
  const unit = metric === "postCount" ? dict.common.posts.toLocaleLowerCase(locale) : dict.profile.minutes;
  const formatDay = (index: number) => new Date(days[index].date + "T00:00:00").toLocaleDateString(locale, { day: "2-digit", month: "2-digit" });
  const metrics = [
    { key: "postCount", Icon: BookOutlined, label: dict.profile.readArticles, value: data.readCount ?? 0, previous: data.previousReadCount ?? 0 },
    { key: "readingMinutes", Icon: ClockCircleOutlined, label: dict.profile.readingTime, value: data.readingMinutes ?? 0, previous: data.previousReadingMinutes ?? 0 },
  ] as const;
  const detail = last >= 0 ? `${formatDay(current)} · ${values[current].toLocaleString(locale)} ${unit}` : "";

  return (
    <div className={panel}>
      <div role="group" aria-label={dict.profile.readingActivityChart} className="grid grid-cols-2 gap-2 sm:gap-4">
        {metrics.map(({ key, Icon, label, value, previous }) => (
          <button key={key} type="button" aria-pressed={metric === key} onClick={() => setMetric(key)}
            className="flex cursor-pointer flex-col items-start gap-1.5 rounded-xl border border-(--border-subtle) p-3 text-left transition-colors hover:border-primary-ink/50 aria-pressed:border-primary-ink/40 aria-pressed:bg-(--primary-light) sm:px-5 sm:py-4">
            <span className="flex flex-wrap items-center gap-2 text-[13px] font-semibold sm:text-sm"><Icon aria-hidden className="text-primary-ink" />{label}</span>
            <span className="text-2xl font-bold tabular-nums sm:text-3xl">{value.toLocaleString(locale)}{key === "readingMinutes" && <span className="ml-1.5 text-sm font-medium">{dict.profile.minutes}</span>}</span>
            <span className="text-xs text-text-secondary sm:text-[13px]"><strong>{periodChange(value, previous)}</strong> {dict.profile.vsPrevious}</span>
          </button>
        ))}
      </div>
      {max === 0 ? (
        <div className="mt-5 flex flex-col items-center justify-center gap-3 rounded-xl bg-(--surface-muted) px-4 py-6 text-center text-sm text-text-secondary">
          <div aria-hidden className="h-24 w-48 bg-[url('/images/posts-library.svg')] bg-contain bg-center bg-no-repeat" />
          {metric === "postCount" ? dict.reports.empty : dict.profile.noMinutes}
        </div>
      ) : (
        <div className="mt-5">
          <div className="flex flex-wrap items-center justify-between gap-2 text-[13px]">
            <h3 className="font-semibold">{dict.profile.byDay}</h3>
            <span className="font-semibold text-primary-ink tabular-nums">{detail}</span>
          </div>
          <div className="relative mt-4 flex h-36 focus-within:outline-2 focus-within:outline-primary-ink focus-within:outline-offset-4 items-end justify-between border-b border-(--border-subtle)">
            {[0, 1, 2].map(line => <span key={line} aria-hidden className="absolute inset-x-0 border-t border-dashed border-(--border-subtle)" style={{ top: `${line * 33.33}%` }} />)}
            {values.map((value, index) => (
              <div aria-hidden key={days[index].date} className="relative flex h-full min-w-0 flex-1 items-end justify-center">
                <span style={{ height: value ? `${value / max * 100}%` : "3px" }}
                  className={`w-[73%] max-w-10 rounded-t-md ${index === current ? "bg-primary-ink" : value ? "bg-[#65b39f] dark:bg-[#439781]" : "bg-(--border-subtle)"}`} />
              </div>
            ))}
            <input type="range" min={0} max={last} value={current} aria-label={dict.profile.byDay} aria-valuetext={detail}
              onChange={event => setSelected(event.currentTarget.valueAsNumber)}
              onPointerMove={event => {
                if (event.pointerType !== "mouse") return;
                const rect = event.currentTarget.getBoundingClientRect();
                setSelected(Math.max(0, Math.min(last, Math.floor((event.clientX - rect.left) / rect.width * days.length))));
              }}
              className="absolute inset-0 h-full w-full cursor-crosshair opacity-0" />
          </div>
          <div aria-hidden className="mt-2 flex justify-between text-xs text-text-secondary tabular-nums">
            {Array.from({ length: 7 }, (_, i) => <span key={i} className={i % 2 ? "hidden sm:inline" : ""}>{formatDay(Math.round(i * last / 6))}</span>)}
          </div>
        </div>
      )}
      <p className="mt-4 text-[13px] leading-relaxed text-text-secondary">{dict.reports.readingNote}</p>
    </div>
  );
}

function Progress({ data }: { data: ReaderDashboard }) {
  const { dict } = useLanguage();
  const labels = dict.reports;
  const read = data.readCount ?? 0;
  const finished = data.completedCount ?? 0;
  const days = data.days ?? [];
  const active = days.filter(day => day.postCount > 0).length;
  const percent = read ? Math.round(finished / read * 100) : 0;
  return (
    <section className={panel}>
      <h3 className="flex items-center gap-2.5 text-lg font-bold"><ReadOutlined aria-hidden className="text-primary-ink" />{labels.progress}</h3>
      <div className="my-5 flex items-center gap-5">
        <div className="relative grid size-[88px] shrink-0 place-items-center text-xl font-bold text-primary-ink">
          <svg aria-hidden viewBox="0 0 100 100" className="absolute inset-0 -rotate-90">
            <circle cx="50" cy="50" r="44" stroke="currentColor" opacity=".13" strokeWidth="9" fill="none" />
            <circle cx="50" cy="50" r="44" stroke="currentColor" opacity={percent ? 1 : 0} strokeWidth="9" strokeLinecap="round" fill="none" pathLength="100" strokeDasharray={`${percent} 100`} />
          </svg>
          {percent}%
        </div>
        <dl className="min-w-0 flex-1 space-y-2 text-sm">
          {[[labels.finished, finished], [labels.unfinished, Math.max(0, read - finished)], [labels.activeDays, `${active}/${days.length}`]].map(([label, value]) => (
            <div key={label} className="flex justify-between gap-2"><dt className="text-text-secondary">{label}</dt><dd className="font-bold tabular-nums">{value}</dd></div>
          ))}
        </dl>
      </div>
      <div className="border-t border-(--border-subtle) pt-4">
        {!!data.unfinishedPosts?.length ? (
          <>
            <h3 className="mb-1 text-base font-bold">{labels.resume}</h3>
            {data.unfinishedPosts.map(post => (
              <Link href={`/posts/${post.slug}`} key={post.postId} className="group block py-2.5 text-sm font-semibold text-inherit! hover:text-primary-ink!">
                <span className="flex items-center justify-between gap-3">
                  <span className="truncate">{post.title}</span>
                  <span className="text-[13px] text-primary-ink tabular-nums">{post.readingProgress ?? 0}%</span>
                </span>
                <span className="mt-2 block h-1.5 overflow-hidden rounded-full bg-(--surface-muted)">
                  <span className="block h-full rounded-full bg-[#65b39f] group-hover:bg-primary-ink" style={{ width: `${post.readingProgress ?? 0}%` }} />
                </span>
              </Link>
            ))}
          </>
        ) : (
          <>
            <p className="text-sm leading-relaxed text-text-secondary">{read ? dict.profile.allDone : dict.profile.startReading}</p>
            <Link href="/posts" className="inline-flex min-h-11 items-center gap-2 text-sm font-semibold text-primary-ink! hover:underline">{dict.myPosts.explorePosts}<ArrowRightOutlined aria-hidden /></Link>
          </>
        )}
      </div>
    </section>
  );
}

export function ReadingReport({ data }: { data: ReaderDashboard }) {
  const { dict } = useLanguage();
  const labels = dict.reports;
  return (
    <>
      <div className="grid min-w-0 items-stretch gap-5 lg:grid-cols-[minmax(0,1.7fr)_minmax(340px,1fr)]">
        <ReadingChart data={data} />
        <Progress data={data} />
      </div>
      <div className="space-y-3">
        <DailyReport filename="reading" columns={dailyColumns(data.days, {
          postCount: dict.profile.readArticles,
          completedCount: labels.finished,
          readingMinutes: labels.minutes,
          savedCount: labels.saved,
          commentCount: labels.comments,
        })} />
        <dl className="flex flex-wrap gap-x-6 gap-y-2 px-1 text-[13px] text-text-secondary">
          {[[labels.approved, data.approvedComments], [labels.pending, data.pendingComments], [labels.saved, data.newSavedCount]].map(([label, count]) => (
            <div key={label} className="flex items-center gap-2"><dt>{label}</dt><dd className="font-bold text-foreground">{count ?? 0}</dd></div>
          ))}
        </dl>
      </div>
    </>
  );
}
