"use client";

import { Suspense } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { App } from "antd";
import { AppstoreOutlined, ReadOutlined, UnorderedListOutlined } from "@ant-design/icons";
import { FilterSelect } from "@/components/public/FilterSelect";
import { PublicHeader } from "@/components/public/PublicHeader";
import { PublicFooter } from "@/components/public/PublicFooter";
import { ArticleCard } from "@/components/public/HomeStories";
import { NewsletterWidget } from "@/components/public/NewsletterWidget";
import { TrendingTagsWidget } from "@/components/public/TrendingTagsWidget";
import { FeaturedAuthorsWidget } from "@/components/public/FeaturedAuthorsWidget";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { InfiniteScrollTrigger } from "@/components/public/InfiniteScrollTrigger";
import { useInfinitePosts, useSavedPostIds, useSavePost, useUnsavePost } from "@/services/postService";
import { usePublicContentOverview } from "@/services/publicContentService";
import { usePublicPostViews } from "@/hooks/usePublicPostViews";
import { useAuthSession } from "@/hooks/useAuthSession";
import { useLanguage } from "@/contexts/LanguageContext";

function changeFilter(key: "category" | "sort" | "view", value: string) {
  const url = new URL(window.location.href);
  if (value) url.searchParams.set(key, value);
  else url.searchParams.delete(key);
  if (url.href !== window.location.href) window.history.pushState(null, "", url);
}

function Archive() {
  const { dict, locale } = useLanguage();
  const { message } = App.useApp();
  const params = useSearchParams();
  const category = params.get("category") || "";
  const sortBy = params.get("sort") === "popular" ? "popular" : "newest";
  const list = params.get("view") === "list";
  const router = useRouter();
  const { isAuthenticated } = useAuthSession();
  const { data: saved, mutate: refreshSaved } = useSavedPostIds(isAuthenticated);
  const { trigger: save } = useSavePost();
  const { trigger: unsave } = useUnsavePost();
  const savedIds = new Set(isAuthenticated ? saved?.postIds : []);
  const { data: overview, error: categoryError, mutate: retryCategories } = usePublicContentOverview();
  const categories = overview?.categories ?? [];
  const shortcuts = categories.filter(item => !item.parentId && item.postCount > 0)
    .sort((a, b) => b.postCount - a.postCount).slice(0, 4);
  const active = categories.find(item => item.slug === category);
  const { data, error, isLoading, mutate, hasMore, isLoadingMore, loadMore } = useInfinitePosts({
    categorySlug: category || undefined, sortBy, limit: 10,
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

  const chip = "min-h-11 max-w-full cursor-pointer rounded-full border border-(--border-subtle) bg-(--surface-card) px-4 text-sm font-medium wrap-anywhere text-text-secondary transition-colors hover:border-primary/50 hover:text-primary-ink aria-pressed:border-primary aria-pressed:bg-primary aria-pressed:text-white";
  return (
    <main className="mx-auto w-full max-w-7xl flex-1 space-y-5 px-4 py-5 sm:space-y-6 sm:px-6 sm:py-8">
      <header className="relative isolate flex min-h-32 flex-col justify-center overflow-hidden rounded-3xl border border-primary/10 bg-(--primary-light) px-5 py-6 sm:min-h-40 sm:px-8 lg:px-10">
        <div aria-hidden className="absolute inset-y-0 right-3 -z-10 hidden w-[36%] bg-[url('/images/posts-library.svg')] bg-contain bg-right bg-no-repeat sm:block lg:right-10 dark:opacity-85" />
        <div className="sm:w-[63%]">
          <div className="flex flex-wrap items-center gap-3">
            <h1 className="text-[26px] leading-tight font-bold tracking-tight wrap-anywhere text-[#153f38] sm:text-[32px] dark:text-white">
              {active?.name || dict.posts.title}
            </h1>
            <span role="status" className="rounded-full bg-(--surface-card) px-3 py-1 text-sm font-semibold text-primary-ink tabular-nums empty:hidden">
              {data && <>{(data.totalCount ?? posts.length).toLocaleString(locale)} <span className="sr-only">{dict.common.posts}</span></>}
            </span>
          </div>
          <p className="mt-2 text-sm leading-relaxed text-text-secondary sm:text-[15px]">{dict.posts.subtitle}</p>
        </div>
      </header>

      <div className="flex flex-wrap items-center justify-between gap-2 sm:gap-4">
        <div role="group" aria-label={dict.nav.categories} className="hidden min-w-0 flex-1 flex-wrap items-center gap-2 lg:flex max-xl:[&>button:nth-child(n+5)]:hidden">
          <button type="button" aria-pressed={!category} onClick={() => changeFilter("category", "")} className={chip}>{dict.posts.filterAll}</button>
          {shortcuts.map(item => (
            <button type="button" key={item.id} aria-pressed={category === item.slug}
              onClick={() => changeFilter("category", item.slug)} className={chip}>{item.name}</button>
          ))}
        </div>
        <FilterSelect label={dict.search.categoryFilter} value={category} className="basis-full sm:max-w-60 sm:flex-1 lg:max-w-48"
          onChange={value => changeFilter("category", value)}
          options={[
            { value: "", label: dict.nav.categories + " · " + dict.posts.filterAll },
            ...categories.map(item => ({ value: item.slug, label: item.name })),
          ]} />
        <FilterSelect label={dict.search.sortFilter} value={sortBy} className="max-sm:flex-1 sm:w-44"
          onChange={value => changeFilter("sort", value === "newest" ? "" : value)}
          options={[
            { value: "newest", label: dict.search.sortNewest },
            { value: "popular", label: dict.search.sortViews },
          ]} />
        <div className="flex shrink-0 rounded-xl border border-(--border-subtle) bg-(--surface-card)">
          {[false, true].map(isList => {
            const label = isList ? dict.search.listView : dict.search.gridView;
            return (
              <button key={label} type="button" title={label} aria-label={label} aria-pressed={isList === list}
                onClick={() => changeFilter("view", isList ? "list" : "")}
                className="grid size-11 cursor-pointer place-items-center rounded-[11px] text-lg text-text-secondary transition-colors hover:text-primary-ink aria-pressed:bg-(--primary-light) aria-pressed:text-primary-ink">
                {isList ? <UnorderedListOutlined aria-hidden /> : <AppstoreOutlined aria-hidden />}
              </button>
            );
          })}
        </div>
      </div>
      <PublicRequestState error={overview ? undefined : categoryError} onRetry={() => void retryCategories().catch(() => undefined)} />

      <div className="grid grid-cols-1 items-start gap-6 lg:grid-cols-[minmax(0,1fr)_32%] xl:gap-8">
        <section aria-labelledby="archive-results" className="min-w-0">
          <h2 id="archive-results" className="sr-only">{dict.nav.articles}</h2>
          <PublicRequestState error={data ? undefined : error} onRetry={() => void mutate().catch(() => undefined)} />
          {data && !posts.length && (
            <div role="status" className="rounded-2xl border border-(--border-subtle) bg-(--surface-card) px-5 py-14 text-center">
              <ReadOutlined aria-hidden className="text-3xl text-primary-ink" />
              <p className="mt-3 text-lg font-semibold">{dict.search.noResults}</p>
              {category && <button type="button" className="mt-3 min-h-11 cursor-pointer rounded-full bg-primary px-5 text-sm font-semibold text-white hover:bg-(--primary-hover)"
                onClick={() => changeFilter("category", "")}>{dict.posts.title}</button>}
            </div>
          )}
          <div className={`grid grid-cols-1 gap-5 xl:gap-6 ${list ? "" : "sm:grid-cols-2"}`}>
            {isLoading && <>
              <span className="sr-only" role="status">{dict.common.loadingData}</span>
              {[0, 1, 2, 3].map(index => <div key={index} aria-hidden className={`rounded-2xl bg-(--surface-muted) motion-safe:animate-pulse ${list ? "h-56" : "h-96"}`} />)}
            </>}
            {posts.map(post => <ArticleCard key={post.id} post={post} list={list} saved={savedIds.has(post.numericId)} onSave={toggleSave} />)}
          </div>
          {data && <InfiniteScrollTrigger hasMore={hasMore} loading={isLoadingMore} onLoadMore={loadMore} error={error} />}
        </section>

        <aside className="grid grid-cols-1 gap-5 sm:grid-cols-2 lg:grid-cols-1 xl:gap-6">
          <TrendingTagsWidget tagClassName="bg-(--surface-muted)! text-sm text-primary-ink! hover:underline" />
          <FeaturedAuthorsWidget />
          <NewsletterWidget className="bg-(--primary-light)! sm:col-span-2 lg:col-span-1" />
        </aside>
      </div>
    </main>
  );
}

export default function PostsListPage() {
  return (
    <div className="flex min-h-screen flex-col bg-background text-foreground">
      <PublicHeader />
      <Suspense fallback={<main className="min-h-screen flex-1" />}>
        <Archive />
      </Suspense>
      <PublicFooter />
    </div>
  );
}
