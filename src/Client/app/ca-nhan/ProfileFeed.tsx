import { useState } from "react";
import { MediaImage } from "@/components/common/MediaImage";
import Link from "next/link";
import { BookOutlined, ClockCircleOutlined, FireFilled, HistoryOutlined, ReadOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { useMediaUrls } from "@/hooks/usePublicPostViews";
import { usePosts } from "@/services/postService";
import type { ReaderDashboard } from "@/services/publicContentService";
import { ViewAll } from "@/components/public/HomeStories";
import { PublicRequestState } from "@/components/public/PublicRequestState";

function Cover({ url, sizes }: { url?: string; sizes: string }) {
  const [failed, setFailed] = useState("");
  return (
    <MediaImage fill alt="" sizes={sizes} src={url && failed !== url ? url : "/images/search-book.svg"}
      onError={() => setFailed(url ?? "")}
      className="object-cover motion-safe:transition-transform motion-safe:duration-300 motion-safe:group-hover:scale-105" />
  );
}

const panel = "min-w-0 rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-5 shadow-2xs sm:p-6";

export function ProfileFeed({ data, loading = false }: { data?: ReaderDashboard; loading?: boolean }) {
  const { dict, locale } = useLanguage();
  const activities = data?.activities?.slice(0, 5) ?? [];
  const categories = data?.categories?.slice(0, 5) ?? [];
  const popular = usePosts({ limit: 3 + activities.length, sortBy: "popular", categoryId: categories[0]?.id }, undefined, !loading);
  const recent = new Set(activities.map(item => item.postId));
  const posts = (popular.data?.posts ?? []).filter(post => !recent.has(post.id)).slice(0, 3);
  const covers = useMediaUrls(loading || popular.isLoading ? [] : [
    ...activities.map(item => item.coverMediaId), ...posts.map(post => post.coverMediaId ?? 0),
  ]);
  const date = new Intl.DateTimeFormat(locale, { day: "numeric", month: "short", hour: "2-digit", minute: "2-digit" });
  return (
    <>
      {data && (activities.length > 0 || categories.length > 0) && (
        <div className={`grid gap-5 ${activities.length && categories.length ? "lg:grid-cols-[minmax(0,1.7fr)_minmax(340px,1fr)]" : ""}`}>
          {activities.length > 0 && (
            <section className={panel}>
              <div className="mb-2 flex flex-wrap items-center justify-between gap-x-2">
                <h2 className="flex items-center gap-2.5 text-lg font-bold"><HistoryOutlined aria-hidden className="text-primary-ink" />{dict.profile.recentActivity}</h2>
                <ViewAll href="/bai-viet-cua-toi?tab=history" />
              </div>
              <ul className="divide-y divide-(--border-subtle)">
                {activities.map(activity => (
                  <li key={`${activity.type}-${activity.postId}`}>
                    <Link href={`/posts/${activity.slug}`} className="group flex items-center gap-4 py-3 text-inherit! hover:text-primary-ink!">
                      <div className="relative size-16 shrink-0 overflow-hidden rounded-xl bg-(--surface-muted) sm:w-24">
                        <Cover url={covers.data?.[activity.coverMediaId]} sizes="96px" />
                      </div>
                      <div className="min-w-0 flex-1">
                        <div className="mb-1 flex flex-wrap items-center gap-x-3 gap-y-1 text-xs text-text-secondary sm:text-[13px]">
                          <span className="font-semibold text-primary-ink">{activity.type === "save" ? dict.profile.savedActivity : dict.profile.readActivity}</span>
                          {Number.isFinite(Date.parse(activity.occurredAt)) && <time dateTime={activity.occurredAt}>{date.format(new Date(activity.occurredAt))}</time>}
                        </div>
                        <h3 className="line-clamp-2 text-[15px] font-bold wrap-anywhere">{activity.title}</h3>
                      </div>
                    </Link>
                  </li>
                ))}
              </ul>
            </section>
          )}
          {categories.length > 0 && (
            <section className={panel}>
              <div className="mb-5 flex flex-wrap items-center justify-between gap-x-2">
                <h2 className="flex items-center gap-2.5 text-lg font-bold"><BookOutlined aria-hidden className="text-primary-ink" />{dict.profile.favoriteCategories}</h2>
                <ViewAll href="/categories" />
              </div>
              <ul className="space-y-6">
                {categories.map(category => (
                  <li key={category.id}>
                    <div className="flex items-center justify-between gap-3 text-sm">
                      <span className="font-semibold wrap-anywhere">{category.name}</span>
                      <span className="shrink-0 text-[13px] text-text-secondary">{category.postCount} {dict.common.posts.toLocaleLowerCase(locale)}</span>
                    </div>
                    <div className="mt-2 h-2 overflow-hidden rounded-full bg-(--surface-muted)">
                      <div className="h-full rounded-full bg-primary-ink" style={{ width: `${category.postCount / Math.max(1, data.readCount ?? 0) * 100}%` }} />
                    </div>
                  </li>
                ))}
              </ul>
            </section>
          )}
        </div>
      )}
      <PublicRequestState loading={popular.isLoading} error={popular.error} onRetry={() => void popular.mutate().catch(() => undefined)} />
      {posts.length > 0 && (
        <section className="space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-x-2">
            <h2 className="flex items-center gap-2.5 text-xl font-bold tracking-tight sm:text-2xl">
              {data ? <><ReadOutlined aria-hidden className="text-primary-ink" />{dict.myPosts.recommendations}</>
                : <><FireFilled aria-hidden className="text-orange-500!" />{dict.home.mostRead}</>}
            </h2>
            <ViewAll href={data ? "/posts" : "/posts?sort=popular"} />
          </div>
          <div className="grid gap-5 md:grid-cols-3">
            {posts.map(post => (
              <Link key={post.id} href={`/posts/${post.slug}`} className="group flex min-w-0 flex-col overflow-hidden rounded-2xl border border-(--border-subtle) bg-(--surface-card)! text-inherit! shadow-2xs transition-shadow hover:shadow-md">
                <div className="relative aspect-[2] overflow-hidden bg-(--surface-muted)"><Cover url={covers.data?.[post.coverMediaId ?? 0]} sizes="(min-width: 768px) 33vw, 100vw" /></div>
                <div className="flex flex-1 flex-col items-start gap-2 p-5">
                  <span className="text-[13px] font-semibold text-primary-ink">{post.category?.name || dict.common.uncategorized}</span>
                  <h3 className="mb-1 line-clamp-2 text-lg leading-snug font-bold tracking-tight wrap-anywhere group-hover:text-primary-ink">{post.title}</h3>
                  <span className="mt-auto inline-flex items-center gap-1.5 text-[13px] text-text-secondary"><ClockCircleOutlined aria-hidden />{Math.max(1, post.readingTimeMinutes ?? 1)} {dict.common.minRead}</span>
                </div>
              </Link>
            ))}
          </div>
        </section>
      )}
    </>
  );
}
