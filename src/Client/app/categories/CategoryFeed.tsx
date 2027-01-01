"use client";

import { FilterSelect } from "@/components/public/FilterSelect";
import type { ReactNode } from "react";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { App } from "antd";
import { ReadOutlined } from "@ant-design/icons";
import { ArticleCard } from "@/components/public/HomeStories";
import { NewsletterWidget } from "@/components/public/NewsletterWidget";
import { FeaturedAuthorsWidget } from "@/components/public/FeaturedAuthorsWidget";
import { TrendingTagsWidget } from "@/components/public/TrendingTagsWidget";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { InfiniteScrollTrigger } from "@/components/public/InfiniteScrollTrigger";
import { useInfinitePosts, useSavedPostIds, useSavePost, useUnsavePost } from "@/services/postService";
import { useAuthSession } from "@/hooks/useAuthSession";
import { usePublicPostViews } from "@/hooks/usePublicPostViews";
import { useLanguage } from "@/contexts/LanguageContext";
import { readingTimeRanges } from "@/libs/publicContent";

export function categoryHref(slug: string, filters: URLSearchParams) {
  const query = new URLSearchParams();
  for (const key of ["sort", "duration"]) {
    const value = filters.get(key);
    if (value) query.set(key, value);
  }
  return `/categories/${encodeURIComponent(slug)}${query.size ? "?" + query : ""}`;
}

export function changeFilter(key: "category" | "sort" | "duration", value: string) {
  const url = new URL(window.location.href);
  if (value) url.searchParams.set(key, value);
  else url.searchParams.delete(key);
  if (url.href !== window.location.href) window.history.pushState(null, "", url);
}

type FeedProps = {
  slug: string;
  children?: ReactNode;
} & (
  | { detail: true }
  | { detail?: false; title: ReactNode; onClearCategory: () => void }
);

export function CategoryFeed(props: FeedProps) {
  const { slug, detail } = props;
  const sidebarSlug = detail ? slug : undefined;
  const { dict, locale } = useLanguage();
  const { message } = App.useApp();
  const params = useSearchParams();
  const sort = params.get("sort") === "popular" ? "popular" : "";
  const durationParam = params.get("duration") || "";
  const duration = readingTimeRanges(durationParam).length ? durationParam : "";
  const router = useRouter();
  const { isAuthenticated } = useAuthSession();
  const { data: saved, mutate: refreshSaved } = useSavedPostIds(isAuthenticated);
  const { trigger: save } = useSavePost();
  const { trigger: unsave } = useUnsavePost();
  const savedIds = new Set(isAuthenticated ? saved?.postIds : []);

  const { data, error, isLoading, mutate, hasMore, isLoadingMore, loadMore } = useInfinitePosts({
    categorySlug: slug || undefined, limit: 8, sortBy: sort || "newest", readingTimeRanges: readingTimeRanges(duration),
  });
  const posts = usePublicPostViews(data?.posts);

  async function toggleSave(id: number) {
    if (!isAuthenticated) {
      router.push("/login?returnUrl=" + encodeURIComponent(window.location.pathname + window.location.search));
      return;
    }
    try {
      if (savedIds.has(id)) await unsave(id);
      else await save(id);
      await refreshSaved();
    } catch {
      message.error(dict.common.savePostError);
    }
  }

  const action = "mt-4 inline-flex min-h-11 cursor-pointer items-center rounded-full bg-primary! px-5 text-sm font-semibold text-white! hover:bg-(--primary-hover)!";

  return (
    <section id="category-feed" tabIndex={-1} aria-labelledby="feed-title" className="scroll-mt-24 space-y-5 focus:outline-none">
      <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-3">
        <div className="flex min-w-0 flex-wrap items-center gap-3">
          <h2 id="feed-title" className="flex min-w-0 items-center gap-2.5 text-xl font-bold tracking-tight wrap-anywhere sm:text-2xl">
            <span aria-hidden className="h-5 w-1.5 shrink-0 rounded-full bg-primary-ink" />
            {detail ? dict.categories.topicArticles : props.title}
          </h2>
          {data && <span role="status" className="rounded-full bg-(--primary-light) px-3 py-1 text-sm font-semibold text-primary-ink tabular-nums">
            {(data.totalCount ?? posts.length).toLocaleString(locale)} <span className="sr-only">{dict.common.posts}</span>
          </span>}
        </div>
        <div className="flex min-w-0 gap-2 max-sm:w-full sm:gap-3">
          <FilterSelect label={dict.search.sortFilter} value={sort} className="max-sm:flex-1 sm:w-44"
            onChange={value => changeFilter("sort", value)}
            options={[
              { value: "", label: dict.categories.sortNewest },
              { value: "popular", label: dict.categories.sortMostRead },
            ]} />
          <FilterSelect label={dict.search.durationFilter} value={duration} className="max-sm:flex-1 sm:w-44"
            onChange={value => changeFilter("duration", value)}
            options={[
              { value: "", label: dict.categories.anyDuration },
              { value: "under-5", label: dict.categories.durationUnder5 },
              { value: "5-10", label: dict.categories.duration5to10 },
              { value: "over-10", label: dict.categories.durationOver10 },
            ]} />
        </div>
      </div>

      {props.children}

      <div className="grid grid-cols-1 items-start gap-6 lg:grid-cols-[minmax(0,1fr)_32%] xl:gap-8">
        <div className="min-w-0">
          <PublicRequestState error={data ? undefined : error} onRetry={() => void mutate().catch(() => undefined)} />
          {data && !posts.length && (
            <div role="status" className="rounded-2xl border border-(--border-subtle) bg-(--surface-card) px-5 py-14 text-center">
              <ReadOutlined aria-hidden className="text-3xl text-primary-ink" />
              <p className="mt-3 text-lg font-semibold">{duration ? dict.categories.emptyDuration : slug ? dict.categories.empty : dict.search.noResults}</p>
              {duration ? (
                <button type="button" onClick={() => changeFilter("duration", "")} className={action}>{dict.categories.anyDuration}</button>
              ) : detail ? (
                <Link href="/categories" className={action}>{dict.categories.backToTopics}</Link>
              ) : slug && (
                <button type="button" onClick={props.onClearCategory} className={action}>{dict.posts.title}</button>
              )}
            </div>
          )}
          <div className="grid grid-cols-1 gap-5 sm:grid-cols-2 xl:gap-6">
            {isLoading && <>
              <span className="sr-only" role="status">{dict.common.loadingData}</span>
              {[0, 1, 2, 3].map(index => <div key={index} aria-hidden className="h-96 rounded-2xl bg-(--surface-muted) motion-safe:animate-pulse" />)}
            </>}
            {posts.map(post => <ArticleCard key={post.id} post={post} saved={savedIds.has(post.numericId)} onSave={toggleSave} />)}
          </div>
          {data && <InfiniteScrollTrigger hasMore={hasMore} loading={isLoadingMore} onLoadMore={loadMore} error={error} />}
        </div>
        <aside className="grid grid-cols-1 gap-5 sm:grid-cols-2 lg:grid-cols-1 xl:gap-6">
          <TrendingTagsWidget categorySlug={sidebarSlug} tagClassName="bg-(--surface-muted)! text-sm text-primary-ink! hover:underline" />
          <FeaturedAuthorsWidget categorySlug={sidebarSlug} />
          <NewsletterWidget className="bg-(--primary-light)! sm:col-span-2 lg:col-span-1" />
        </aside>
      </div>
    </section>
  );
}
