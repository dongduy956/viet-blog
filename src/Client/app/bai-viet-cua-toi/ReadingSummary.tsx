import Link from "next/link";
import { ArrowRightOutlined, CheckOutlined, FireFilled } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { useSiteSettings } from "@/services/settingsService";
import type { ReaderDashboard } from "@/services/publicContentService";

export function ReadingSummary({ data }: { data: ReaderDashboard }) {
  const { dict, locale } = useLanguage();
  const { monthlyReadingGoal: goal } = useSiteSettings();
  const completed = data.completedCount ?? 0;
  const ratio = Math.min(100, Math.round(completed / goal * 100));
  const days = data.days ?? [];
  let streak = 0;
  for (let i = days.length - 1; i >= 0; i--) {
    if (days[i].postCount > 0) streak++;
    else if (i !== days.length - 1) break;
  }

  return (
    <section className="rounded-2xl border border-primary/10 bg-(--primary-light) p-5 xl:p-6">
      <div className="flex flex-wrap items-center justify-between gap-x-2">
        <h2 className="text-lg font-bold tracking-tight">{dict.myPosts.readingSummary}</h2>
        <Link href="/ca-nhan" className="inline-flex min-h-11 items-center gap-1.5 text-[13px] font-semibold text-primary-ink! hover:underline">
          {dict.myPosts.activityLink}<ArrowRightOutlined aria-hidden className="text-xs" />
        </Link>
      </div>
      <div className="mt-3 flex items-center gap-4 border-b border-primary/15 pb-5">
        <div className="relative grid size-20 shrink-0 place-items-center text-lg font-bold text-primary-ink">
          <svg viewBox="0 0 88 88" aria-hidden className="absolute inset-0 -rotate-90">
            <circle cx="44" cy="44" r="39" stroke="currentColor" opacity=".13" strokeWidth="7" fill="none" />
            <circle cx="44" cy="44" r="39" pathLength="100" stroke="currentColor" strokeWidth="7" fill="none"
              strokeLinecap="round" strokeDasharray={`${ratio} 100`} opacity={ratio ? 1 : 0} />
          </svg>
          {ratio}%
        </div>
        <div>
          <h3 className="text-sm font-medium text-text-secondary">{dict.myPosts.goalPeriod}</h3>
          <p className="my-1 text-lg font-bold">{completed.toLocaleString(locale)} / {goal.toLocaleString(locale)} {dict.common.posts}</p>
          <p className="text-[13px] text-text-secondary">{completed >= goal
            ? dict.myPosts.goalReached : dict.myPosts.goalRemaining.replace("{count}", (goal - completed).toLocaleString(locale))}</p>
        </div>
      </div>
      <div className="mt-5 flex flex-wrap items-center justify-between gap-2">
        <h3 className="flex items-center gap-2 text-sm font-semibold"><FireFilled aria-hidden className="text-orange-500!" />{dict.myPosts.readingStreak}</h3>
        <span className="text-sm font-bold text-primary-ink">{streak} {dict.myPosts.days}</span>
      </div>
      {days.length > 0 && (
        <ul aria-label={dict.myPosts.recentWeek} className="mt-4 flex justify-between gap-1">
          {days.slice(-7).map(day => {
            const read = day.postCount > 0;
            const label = new Date(day.date + "T00:00:00").toLocaleDateString(locale === "vi" ? "vi-VN" : "en-US", { weekday: "short" });
            return (
              <li key={day.date} className="flex flex-col items-center gap-2 text-xs text-text-secondary" title={day.date}>
                <span>{label}</span>
                <span className={`grid size-7 place-items-center rounded-full ${read ? "bg-primary text-white" : "border border-primary/15 bg-(--surface-card)"}`}>
                  {read ? <CheckOutlined aria-hidden /> : <span aria-hidden>–</span>}
                  <span className="sr-only">{day.postCount ?? 0} {dict.common.posts}</span>
                </span>
              </li>
            );
          })}
        </ul>
      )}
    </section>
  );
}
