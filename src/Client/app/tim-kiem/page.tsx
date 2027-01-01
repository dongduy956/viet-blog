"use client";

import { Suspense, useState } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { AppstoreOutlined, CloseOutlined, SearchOutlined, UnorderedListOutlined } from "@ant-design/icons";
import { App } from "antd";
import { usePublicPostViews } from "@/hooks/usePublicPostViews";
import { FilterSelect } from "@/components/public/FilterSelect";
import { PublicHeader } from "@/components/public/PublicHeader";
import { PublicFooter } from "@/components/public/PublicFooter";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { InfiniteScrollTrigger } from "@/components/public/InfiniteScrollTrigger";
import { useLanguage } from "@/contexts/LanguageContext";
import { useAuthSession } from "@/hooks/useAuthSession";
import { useInfinitePosts, useSavedPostIds, useSavePost, useUnsavePost } from "@/services/postService";
import { usePublicContentOverview } from "@/services/publicContentService";
import { SearchBanner } from "./SearchBanner";
import { SearchFilters, type FilterGroup, type FilterKey } from "./SearchFilters";
import { SearchResult } from "./SearchResult";

function SearchContent() {
  const { dict, locale } = useLanguage();
  const { message } = App.useApp();
  const params = useSearchParams();
  const [grid, setGrid] = useState(false);
  const query = params.get("q")?.trim() ?? "";
  const sort = params.get("sort");
  const sortBy = sort === "popular" || sort === "newest" ? sort : "relevance";
  const categories = [...new Set(params.getAll("category").filter(Boolean))];
  const tags = [...new Set(params.getAll("tag").map(tag => tag.replace(/^#/, "")).filter(Boolean))];
  const time = params.getAll("time").find(value => ["24h", "7d", "30d", "1y"].includes(value)) ?? "all";
  const durations = ["<5", "5-10", ">10"].filter(value => params.getAll("duration").includes(value));
  const router = useRouter();
  const { isAuthenticated } = useAuthSession();
  const { data: saved, mutate: refreshSaved } = useSavedPostIds(isAuthenticated);
  const { trigger: save } = useSavePost();
  const { trigger: unsave } = useUnsavePost();
  const savedIds = new Set(isAuthenticated ? saved?.postIds : []);
  const { data: overview, error: overviewError, mutate: retryOverview } = usePublicContentOverview();
  const { data, error, isLoading, mutate, hasMore, isLoadingMore, loadMore } = useInfinitePosts({
    search: query || undefined, limit: 6, sortBy, categorySlugs: categories, tagSlugs: tags,
    publishedSince: time, readingTimeRanges: durations,
  });

  const posts = usePublicPostViews(data?.posts);
  const popularTags = (overview?.tags ?? []).filter(tag => tag.postCount > 0).slice(0, 12);
  const facets = new Map(overview?.facets?.map(facet => [facet.key, facet.postCount]));
  const groups: FilterGroup[] = [
    {
      key: "category", title: dict.search.categoryFilter, selected: categories,
      options: (overview?.categories ?? []).filter(category => !category.parentId)
        .map(category => ({ value: category.slug, label: category.name, count: category.postCount ?? 0 })),
    },
    {
      key: "time", title: dict.search.timeFilter, selected: time === "all" ? [] : [time],
      options: [
        { value: "all", label: dict.search.timeAll },
        { value: "24h", label: dict.search.time24h, count: facets.get("24h") },
        { value: "7d", label: dict.search.time7d, count: facets.get("7d") },
        { value: "30d", label: dict.search.time30d, count: facets.get("30d") },
        { value: "1y", label: dict.search.time1y, count: facets.get("1y") },
      ],
    },
    {
      key: "duration", title: dict.search.durationFilter, selected: durations,
      options: [
        { value: "<5", label: dict.search.durationUnder5, count: facets.get("<5") },
        { value: "5-10", label: dict.search.duration5to10, count: facets.get("5-10") },
        { value: ">10", label: dict.search.durationOver10, count: facets.get(">10") },
      ],
    },
    {
      key: "tag", title: dict.search.tagFilter, selected: tags,
      options: popularTags.map(tag => ({
        value: tags.includes(tag.slug) ? tag.slug : tag.name, label: "#" + tag.name, count: tag.postCount,
      })),
    },
  ];
  const active = groups.flatMap(group => group.selected.map(value => ({
    key: group.key, value, label: group.options.find(option => option.value === value)?.label ?? value,
  })));

  function updateParams(changes: Record<string, string | string[]>) {
    const url = new URL(window.location.href);
    for (const [key, value] of Object.entries(changes)) {
      url.searchParams.delete(key);
      for (const item of Array.isArray(value) ? value : [value]) {
        if (item) url.searchParams.append(key, item);
      }
    }
    if (url.href !== window.location.href) window.history.pushState(null, "", url);
  }

  function toggleFilter(key: FilterKey, value: string) {
    if (key === "time") {
      updateParams({ time: value === "all" || time === value ? "" : value });
      return;
    }
    const selected = groups.find(group => group.key === key)!.selected;
    updateParams({ [key]: selected.includes(value) ? selected.filter(item => item !== value) : [...selected, value] });
  }

  function clearFilters(clearQuery = false) {
    updateParams({ category: "", tag: "", duration: "", time: "", sort: "", q: clearQuery ? "" : query });
  }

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

  return (
    <main className="mx-auto w-full max-w-7xl flex-1 px-4 py-5 sm:px-6 sm:py-6">
      <SearchBanner query={query} suggestions={popularTags.map(tag => tag.name)} onSearch={q => updateParams({ q })} />

      <div className="mt-5 grid grid-cols-[auto_minmax(0,1fr)] items-start gap-x-2 gap-y-4 sm:mt-6 lg:grid-cols-[17.5rem_minmax(0,1fr)] lg:grid-rows-[auto_1fr] lg:gap-x-7">
        <div className="lg:row-span-2">
          <SearchFilters groups={groups} count={active.length} onToggle={toggleFilter} onReset={() => clearFilters()}
            error={overview ? undefined : overviewError} onRetry={() => void retryOverview().catch(() => undefined)} />
        </div>

        <div className="contents lg:flex lg:min-h-11 lg:items-center lg:justify-between lg:gap-4">
          <h2 aria-live="polite" aria-atomic="true" className="order-1 col-span-2 flex min-w-0 items-center gap-2.5 text-xl font-bold tracking-tight lg:order-none lg:text-[22px]">
            <span className="min-w-0 wrap-anywhere">
              {query ? <>{dict.search.resultsFor} “{query}”</> : active.length ? dict.search.results : dict.search.allPosts}
            </span>
            {data && <span className="shrink-0 rounded-full bg-(--primary-light) px-3 py-1 text-sm font-semibold text-primary tabular-nums dark:text-emerald-300">
              {(data.totalCount ?? 0).toLocaleString(locale)} <span className="sr-only">{dict.common.posts}</span>
            </span>}
          </h2>
          <div className="flex shrink-0 items-center justify-end gap-3">
            <div className="relative flex min-w-0 items-center gap-3 text-sm">
              <span className="hidden text-slate-600 sm:inline lg:hidden xl:inline dark:text-slate-400">{dict.search.sortFilter}</span>
              <FilterSelect label={dict.search.sortFilter} value={sortBy} className="w-44 max-sm:w-36"
                onChange={value => updateParams({ sort: value === "relevance" ? "" : value })}
                options={[
                  { value: "relevance", label: dict.search.sortRelevance },
                  { value: "newest", label: dict.search.sortNewest },
                  { value: "popular", label: dict.search.sortViews },
                ]} />
            </div>
            <div className="hidden rounded-xl border border-(--border-subtle) bg-(--surface-card) p-1 sm:flex">
              {[false, true].map(isGrid => {
                const label = isGrid ? dict.search.gridView : dict.search.listView;
                return (
                  <button type="button" key={label} aria-pressed={grid === isGrid} aria-label={label} title={label} onClick={() => setGrid(isGrid)}
                    className={`grid size-9 cursor-pointer place-items-center rounded-lg text-lg transition-colors ${grid === isGrid ? "bg-(--primary-light) text-primary dark:text-emerald-300" : "text-slate-500 hover:bg-(--surface-muted) dark:text-slate-400"}`}>
                    {isGrid ? <AppstoreOutlined aria-hidden /> : <UnorderedListOutlined aria-hidden />}
                  </button>
                );
              })}
            </div>
          </div>
        </div>

        <div className="order-2 col-span-2 min-w-0 space-y-4 lg:col-span-1 lg:col-start-2">
          {active.length > 0 && (
            <div className="flex flex-wrap items-center gap-2">
              {active.map(({ key, value, label }) => (
                <button key={key + value} type="button" aria-label={`${dict.search.removeFilter} ${label}`} onClick={() => toggleFilter(key, value)}
                  className="flex min-h-9 max-w-full cursor-pointer items-center gap-2 rounded-full bg-(--primary-light) px-3 text-sm font-medium text-primary hover:underline dark:text-emerald-300">
                  <span className="truncate">{label}</span><CloseOutlined aria-hidden className="text-[11px]" />
                </button>
              ))}
              <button type="button" onClick={() => clearFilters()} className="cursor-pointer p-2 text-sm font-medium hover:underline lg:hidden">{dict.search.clearAll}</button>
            </div>
          )}
          <PublicRequestState loading={isLoading} error={data ? undefined : error} onRetry={() => void mutate().catch(() => undefined)} />
          {data && !data.posts.length && (
            <div role="status" className="rounded-2xl border border-(--border-subtle) bg-(--surface-card) px-6 py-14 text-center">
              <SearchOutlined aria-hidden className="text-3xl text-primary dark:text-emerald-300" />
              <h3 className="mt-4 text-xl font-semibold">{dict.search.noResults}</h3>
              <p className="mt-2 text-sm text-slate-600 dark:text-slate-300">{dict.search.noResultsHint}</p>
              <button type="button" onClick={() => clearFilters(true)} className="mt-6 min-h-11 cursor-pointer rounded-xl bg-primary px-5 text-sm font-semibold text-white hover:bg-(--primary-hover)">
                {dict.search.viewAllPosts}
              </button>
            </div>
          )}
          {data && (
            <>
              <div className={`grid gap-4 ${grid ? "sm:grid-cols-2" : "grid-cols-1"}`}>
                {posts.map(post => (
                  <SearchResult key={post.id} post={post} grid={grid} saved={savedIds.has(post.numericId)} onSave={toggleSave} />
                ))}
              </div>
              <InfiniteScrollTrigger hasMore={hasMore} loading={isLoadingMore} onLoadMore={loadMore} error={error} />
            </>
          )}
        </div>
      </div>
    </main>
  );
}

export default function SearchPage() {
  return (
    <Suspense fallback={<div className="min-h-screen bg-background" />}>
      <div className="flex min-h-screen flex-col bg-background text-foreground">
        <PublicHeader />
        <SearchContent />
        <PublicFooter />
      </div>
    </Suspense>
  );
}
