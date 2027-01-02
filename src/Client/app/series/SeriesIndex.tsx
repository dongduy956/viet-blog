"use client";

import Link from "next/link";
import { ArrowRightOutlined, FileTextOutlined, OrderedListOutlined } from "@ant-design/icons";
import { InfiniteScrollTrigger } from "@/components/public/InfiniteScrollTrigger";
import { PublicFooter } from "@/components/public/PublicFooter";
import { PublicHeader } from "@/components/public/PublicHeader";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { useLanguage } from "@/contexts/LanguageContext";
import { useCursorFeed } from "@/hooks/useCursorFeed";
import { useMediaUrls } from "@/hooks/usePublicPostViews";
import type { ListSeriesResponse, SeriesProfileMessage } from "@/libs/api";
import { getFallbackCover } from "@/libs/publicContent";
import { SERIES_PATH } from "@/services/seriesService";

export function SeriesIndex() {
  const { dict, locale } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const query = useCursorFeed<ListSeriesResponse, SeriesProfileMessage>(SERIES_PATH, { limit: 12 }, "series");
  const series = query.data?.series ?? [];
  const covers = useMediaUrls(series.map(item => item.coverMediaId ?? 0));

  return (
    <div className="flex min-h-screen flex-col bg-background text-foreground">
      <PublicHeader />
      <main className="mx-auto w-full max-w-7xl flex-1 space-y-7 px-4 py-6 sm:px-6 sm:py-9">
        <header className="rounded-3xl border border-primary/10 bg-(--primary-light) px-5 py-7 sm:px-9 sm:py-9 dark:bg-[#142b2b]">
          <h1 className="text-2xl font-bold tracking-tight text-balance text-[#153f38] sm:text-[34px] dark:text-white">{dict.nav.series}</h1>
          <p className="mt-2 max-w-xl leading-relaxed text-text-secondary">
            {t("Những bài viết được xếp theo thứ tự để bạn đọc trọn một chủ đề.", "Posts in a fixed order, so you can read one topic from start to end.")}
          </p>
        </header>
        {!query.data && !query.isLoading && <PublicRequestState error={query.error} onRetry={() => void query.mutate().catch(() => undefined)} />}
        {query.data && !series.length && (
          <div role="status" className="rounded-2xl border border-(--border-subtle) bg-(--surface-card) px-5 py-14 text-center">
            <OrderedListOutlined aria-hidden className="text-3xl text-primary-ink" />
            <p className="mt-3 text-lg font-semibold">{t("Chưa có chuỗi bài nào", "There are no series yet")}</p>
            <Link href="/posts" className="mt-4 inline-flex min-h-11 items-center rounded-full bg-primary! px-5 text-sm font-semibold text-white! hover:bg-(--primary-hover)!">{t("Xem các bài viết", "See the posts")}</Link>
          </div>
        )}
        <ul className="grid gap-5 sm:grid-cols-2 lg:grid-cols-3 xl:gap-6">
          {query.isLoading && [0, 1, 2].map(index => <li key={index} aria-hidden className="h-80 rounded-2xl bg-(--surface-muted) motion-safe:animate-pulse" />)}
          {series.map(item => (
            <li key={item.id}>
              <Link href={`/series/${encodeURIComponent(item.slug)}`}
                className="group flex h-full flex-col overflow-hidden rounded-2xl border border-(--border-subtle) bg-(--surface-card) text-foreground! transition-colors hover:border-primary/50">
                {/* eslint-disable-next-line @next/next/no-img-element */}
                <img src={covers.data?.[item.coverMediaId ?? 0] || getFallbackCover(item.id)} alt="" loading="lazy" width={640} height={360} className="aspect-video w-full bg-(--surface-muted) object-cover" />
                <span className="flex flex-1 flex-col gap-2 p-5">
                  <span className="text-lg leading-snug font-bold wrap-anywhere group-hover:text-primary-ink">{item.title}</span>
                  {item.description && <span className="line-clamp-3 text-[15px] leading-relaxed wrap-anywhere text-text-secondary">{item.description}</span>}
                  <span className="mt-auto flex items-center justify-between gap-3 pt-2 text-sm font-semibold text-primary-ink">
                    <span className="inline-flex items-center gap-2"><FileTextOutlined aria-hidden />{(item.postCount ?? 0).toLocaleString(locale)} {dict.common.posts}</span>
                    <ArrowRightOutlined aria-hidden />
                  </span>
                </span>
              </Link>
            </li>
          ))}
        </ul>
        {query.data && <InfiniteScrollTrigger hasMore={query.hasMore} loading={query.isLoadingMore} onLoadMore={query.loadMore} error={query.error} />}
      </main>
      <PublicFooter />
    </div>
  );
}
