"use client";

import Link from "next/link";
import { ArrowLeftOutlined, ClockCircleOutlined, FileTextOutlined } from "@ant-design/icons";
import { InfiniteScrollTrigger } from "@/components/public/InfiniteScrollTrigger";
import { PublicFooter } from "@/components/public/PublicFooter";
import { PublicHeader } from "@/components/public/PublicHeader";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { useLanguage } from "@/contexts/LanguageContext";
import { usePublicPostViews } from "@/hooks/usePublicPostViews";
import type { SeriesProfileMessage } from "@/libs/api";
import { useInfinitePosts } from "@/services/postService";
import { usePublicSeriesBySlug } from "@/services/seriesService";

export function SeriesPage({ slug, initial }: { slug: string; initial?: SeriesProfileMessage }) {
  const { dict, locale } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const query = usePublicSeriesBySlug(slug);
  const series = query.data?.series ?? initial;
  // The parts of a series are read in the order in which they came out.
  const feed = useInfinitePosts({ seriesId: series?.id, sortBy: "oldest", limit: 20 }, !!series);
  const posts = usePublicPostViews(feed.data?.posts);

  return (
    <div className="flex min-h-screen flex-col bg-background text-foreground">
      <PublicHeader />
      <main className="mx-auto w-full max-w-4xl flex-1 px-4 pt-2 pb-12 sm:px-6 sm:pt-4">
        <Link href="/series" className="inline-flex min-h-11 items-center gap-2 text-sm font-semibold text-primary-ink! hover:underline">
          <ArrowLeftOutlined aria-hidden />{t("Tất cả chuỗi bài", "All series")}
        </Link>
        {!series ? <PublicRequestState loading={query.isLoading} error={query.error} onRetry={() => void query.mutate().catch(() => undefined)} /> : <>
          <header className="mt-2 rounded-3xl border border-primary/10 bg-(--primary-light) px-5 py-7 sm:px-9 sm:py-9 dark:bg-[#142b2b]">
            <p className="text-sm font-semibold text-primary-ink">{dict.nav.series}</p>
            <h1 className="mt-1 text-2xl leading-tight font-bold tracking-tight wrap-anywhere text-balance text-[#153f38] sm:text-[34px] dark:text-white">{series.title}</h1>
            {series.description && <p className="mt-3 leading-relaxed wrap-anywhere whitespace-pre-line text-text-secondary">{series.description}</p>}
            <p className="mt-4 inline-flex items-center gap-2 text-sm font-medium text-primary-ink">
              <FileTextOutlined aria-hidden />{(series.postCount ?? 0).toLocaleString(locale)} {dict.common.posts}
            </p>
          </header>
          {!feed.data && <PublicRequestState loading={feed.isLoading} error={feed.error} onRetry={() => void feed.mutate().catch(() => undefined)} />}
          {feed.data && !posts.length && <p role="status" className="py-12 text-center text-text-secondary">{t("Chuỗi này chưa có bài nào được đăng.", "No post of this series is published yet.")}</p>}
          <ol className="mt-4 divide-y divide-(--border-subtle)">
            {posts.map((post, index) => (
              <li key={post.id}>
                <Link href={`/posts/${post.slug}`} className="group flex gap-4 rounded-2xl px-2 py-5 text-foreground! hover:bg-(--surface-muted) sm:gap-6 sm:px-4">
                  <span aria-hidden className="grid size-10 shrink-0 place-items-center rounded-full bg-(--primary-light) font-bold text-primary-ink tabular-nums">{index + 1}</span>
                  <span className="min-w-0 flex-1">
                    <span className="block text-lg leading-snug font-bold wrap-anywhere group-hover:text-primary-ink sm:text-xl">{post.title}</span>
                    {post.summary && <span className="mt-1.5 line-clamp-2 text-[15px] leading-relaxed wrap-anywhere text-text-secondary">{post.summary}</span>}
                    <span className="mt-2 flex flex-wrap items-center gap-x-4 gap-y-1 text-sm text-text-secondary">
                      <span>{post.publishedAt}</span>
                      <span className="inline-flex items-center gap-1.5"><ClockCircleOutlined aria-hidden />{post.readingTimeMinutes} {dict.common.minRead}</span>
                    </span>
                  </span>
                </Link>
              </li>
            ))}
          </ol>
          {feed.data && <InfiniteScrollTrigger hasMore={feed.hasMore} loading={feed.isLoadingMore} onLoadMore={feed.loadMore} error={feed.error} />}
        </>}
      </main>
      <PublicFooter />
    </div>
  );
}
