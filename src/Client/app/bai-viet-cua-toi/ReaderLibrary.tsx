import { FilterSelect } from "@/components/public/FilterSelect";
import { useState } from "react";
import Link from "next/link";
import { App } from "antd";
import { ArrowRightOutlined, BookOutlined, BulbFilled, HistoryOutlined, TagOutlined, TeamOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { usePublicPostViews } from "@/hooks/usePublicPostViews";
import { mapPublicPost } from "@/libs/publicContent";
import { usePosts, useSavedPosts, useReadingHistory, useSavedPostIds, useSavePost, useUnsavePost } from "@/services/postService";
import { useFollowingUserIds, usePublicAuthorProfiles } from "@/services/userService";
import { usePublicContentOverview, useReaderDashboard } from "@/services/publicContentService";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { InfiniteScrollTrigger } from "@/components/public/InfiniteScrollTrigger";
import { ViewAll } from "@/components/public/HomeStories";
import { FollowedAuthor, LibraryPost } from "./LibraryItems";
import { ReadingSummary } from "./ReadingSummary";

type Tab = "saved" | "history" | "following";

function libraryHref(tab: Tab, category = "") {
  const query = new URLSearchParams();
  if (tab !== "saved") query.set("tab", tab);
  if (category && tab !== "following") query.set("category", category);
  return "/bai-viet-cua-toi" + (query.size ? "?" + query : "");
}

export function ReaderLibrary({ tab, category }: { tab: Tab; category: string }) {
  const { dict, locale } = useLanguage();
  const { message } = App.useApp();
  const [pending, setPending] = useState<number | null>(null);
  const [authorLimit, setAuthorLimit] = useState(12);
  const { trigger: save } = useSavePost();
  const { trigger: unsave } = useUnsavePost();
  const bookmarks = useSavedPostIds();
  const savedIds = new Set(bookmarks.data?.postIds ?? []);
  const filters = { limit: 12, categorySlug: category || undefined };
  const saved = useSavedPosts(filters, tab === "saved");
  const history = useReadingHistory(filters, tab === "history");
  const feed = tab === "saved" ? saved : history;
  const following = tab === "following";
  const followed = useFollowingUserIds(following);
  const authorIds = followed.data?.userIds ?? [];
  const visibleIds = authorIds.slice(0, authorLimit);
  const profiles = usePublicAuthorProfiles(visibleIds);
  const authorMap = new Map(profiles.data?.map(profile => [profile.id, profile]));
  const authors = visibleIds.flatMap(id => {
    const profile = authorMap.get(id);
    return profile ? [profile] : [];
  });
  const dashboard = useReaderDashboard(30);
  const overview = usePublicContentOverview(undefined, !following);
  const categories = overview.data?.categories ?? [];
  const recommendations = usePosts({
    limit: 6, sortBy: "popular", categoryId: dashboard.data?.categories?.[0]?.id,
  }, undefined, !dashboard.isLoading);
  const posts = feed.data?.posts ?? [];
  // A cached ID list can lag behind a freshly loaded saved page.
  if (tab === "saved") posts.forEach(post => savedIds.add(post.id));
  const shown = new Set(posts.map(post => post.id));
  const suggestions = (recommendations.data?.posts ?? []).filter(post => !shown.has(post.id)).slice(0, 3);
  // Resolve article covers and author profiles in one batch across the feed and sidebar.
  const waiting = feed.isLoading || dashboard.isLoading || recommendations.isLoading;
  const views = usePublicPostViews(waiting ? [] : [...posts, ...suggestions]);
  const articles = waiting ? posts.map(post => mapPublicPost(post)) : views.slice(0, posts.length);
  const suggested = views.slice(posts.length);
  const favoriteTags = tab === "saved"
    ? [...new Set(posts.flatMap(post => post.tags?.map(tag => tag.name) ?? []))].slice(0, 8) : [];

  const tabs = {
    saved: { Icon: BookOutlined, title: dict.myPosts.tabSaved, short: dict.myPosts.shortSaved, empty: dict.myPosts.noSavedPosts, hint: dict.myPosts.emptySavedDesc },
    history: { Icon: HistoryOutlined, title: dict.myPosts.tabHistory, short: dict.myPosts.shortHistory, empty: dict.myPosts.noHistory, hint: dict.myPosts.emptyHistoryDesc },
    following: { Icon: TeamOutlined, title: dict.myPosts.tabFollowing, short: dict.myPosts.shortFollowing, empty: dict.myPosts.noFollowing, hint: dict.myPosts.emptyFollowingDesc },
  };
  const current = tabs[tab];
  const loading = following ? followed.isLoading || (profiles.isLoading && !authors.length) : feed.isLoading;
  const error = following ? followed.error || profiles.error : !feed.data && feed.error;
  const empty = following ? !authors.length && authorIds.length <= authorLimit : !articles.length;
  const count = following ? authorIds.length : feed.data?.totalCount ?? articles.length;
  const panel = "min-w-0 rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-5 shadow-2xs xl:p-6";
  const explore = following ? "/authors" : "/posts";
  const exploreLabel = following ? dict.myPosts.exploreAuthors : dict.myPosts.explorePosts;

  async function toggleSave(id: number) {
    if (pending !== null || !bookmarks.data) return;
    setPending(id);
    try {
      if (savedIds.has(id)) await unsave(id);
      else await save(id);
      await Promise.allSettled([bookmarks.mutate(), tab === "saved" && saved.mutate()]);
    } catch {
      message.error(dict.myPosts.saveError);
    } finally {
      setPending(null);
    }
  }

  const bookmarkProps = (id: number) => ({
    saved: savedIds.has(id), pending: pending === id,
    disabled: pending !== null || !bookmarks.data, onSave: toggleSave,
  });

  return (
    <>
      <header className="relative isolate overflow-hidden rounded-3xl border border-primary/10 bg-(--primary-light) px-5 py-6 sm:px-8 sm:py-7 lg:px-10 dark:bg-[#142b2b]">
        <div aria-hidden className="absolute inset-y-0 right-3 -z-10 hidden w-[38%] bg-[url('/images/reading-corner.svg')] bg-contain bg-center bg-no-repeat md:block lg:right-9 dark:opacity-90" />
        <h1 className="text-[26px] leading-tight font-bold tracking-tight text-[#153f38] sm:text-[32px] dark:text-white">{dict.myPosts.title}</h1>
        <p className="mt-2 text-sm leading-relaxed text-text-secondary sm:text-[15px] md:w-[60%]">{dict.myPosts.subtitle}</p>
      </header>

      <nav aria-label={dict.myPosts.library} className="grid grid-cols-3 gap-1 rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-1 sm:flex sm:gap-2 sm:p-1.5">
        {(Object.keys(tabs) as Tab[]).map(key => {
          const { Icon, title, short } = tabs[key];
          return (
            <Link key={key} href={libraryHref(key)} scroll={false} aria-current={key === tab ? "page" : undefined}
              className={`flex min-h-12 flex-col items-center justify-center gap-1 rounded-xl px-1 py-2 text-center text-[13px] font-semibold transition-colors sm:flex-row sm:gap-2 sm:px-5 sm:text-sm ${key === tab
                ? "bg-primary! text-white!" : "text-text-secondary! hover:bg-(--surface-muted)! hover:text-primary-ink!"}`}>
              <Icon aria-hidden className="text-lg" />
              <span className="sm:hidden">{short}</span><span className="hidden sm:inline">{title}</span>
            </Link>
          );
        })}
      </nav>

      <div className="grid grid-cols-1 items-start gap-6 lg:grid-cols-[minmax(0,1fr)_32%] xl:gap-8">
        <section aria-labelledby="library-title" className="min-w-0 space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <h2 id="library-title" className="flex items-center gap-2.5 text-xl font-bold tracking-tight sm:text-2xl">
              <span aria-hidden className="h-5 w-1.5 rounded-full bg-primary-ink" />{current.title}
              {!loading && !error && <span role="status" className="rounded-full bg-(--primary-light) px-3 py-1 text-sm font-semibold text-primary-ink tabular-nums">{count.toLocaleString(locale)}</span>}
            </h2>
            {following ? <Link href="/authors" className="inline-flex min-h-11 items-center gap-2 text-sm font-semibold text-primary-ink! hover:underline">
              {dict.myPosts.exploreAuthors}<ArrowRightOutlined aria-hidden />
            </Link> : (
              <FilterSelect label={dict.myPosts.filterCategory} value={category} className="max-sm:w-full sm:w-52"
                onChange={value => window.history.pushState(null, "", libraryHref(tab, value))}
                options={[
                  { value: "", label: dict.categories.allTopics },
                  ...categories.map(item => ({ value: item.slug, label: item.name })),
                ]} />
            )}
          </div>
          <PublicRequestState error={error} onRetry={() => {
            const retry = !following ? feed.mutate : followed.error ? followed.mutate : profiles.mutate;
            void retry().catch(() => undefined);
          }} />
          <PublicRequestState error={bookmarks.error} onRetry={() => void bookmarks.mutate().catch(() => undefined)} />
          {!following && <PublicRequestState error={overview.error} onRetry={() => void overview.mutate().catch(() => undefined)} />}
          {loading && !error ? (
            <div role="status" className="space-y-4">
              <span className="sr-only">{dict.common.loadingData}</span>
              {[0, 1, 2].map(index => <div key={index} className="h-44 rounded-2xl bg-(--surface-muted) motion-safe:animate-pulse" />)}
            </div>
          ) : empty && !error ? (
            <div role="status" className={`${panel} text-center`}>
              <div className="mx-auto max-w-md py-8 sm:py-12">
                <div className="mx-auto grid size-14 place-items-center rounded-2xl bg-(--primary-light) text-2xl text-primary-ink"><current.Icon aria-hidden /></div>
                <h3 className="mt-5 text-lg font-bold">{category ? dict.myPosts.noCategoryPosts : current.empty}</h3>
                {!category && <p className="mt-2 text-sm leading-relaxed text-text-secondary">{current.hint}</p>}
                <Link href={category ? libraryHref(tab) : explore} className="mt-5 inline-flex min-h-11 items-center gap-2 rounded-full bg-primary! px-5 text-sm font-semibold text-white! hover:bg-(--primary-hover)!">
                  {category ? dict.search.clearAll : exploreLabel}<ArrowRightOutlined aria-hidden />
                </Link>
              </div>
            </div>
          ) : following ? (
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
              {authors.map(profile => <FollowedAuthor key={profile.id} profile={profile} />)}
            </div>
          ) : articles.map((post, index) => <LibraryPost key={post.id} post={post} eager={index === 0} {...bookmarkProps(post.numericId)} />)}
          {following ? !error && <InfiniteScrollTrigger hasMore={authorIds.length > authorLimit} loading={profiles.isLoading}
            onLoadMore={() => setAuthorLimit(limit => limit + 12)} /> : feed.data && (
            <InfiniteScrollTrigger hasMore={feed.hasMore} loading={feed.isLoadingMore} onLoadMore={feed.loadMore} error={feed.error} />
          )}
        </section>
        <aside className="grid min-w-0 grid-cols-1 gap-5 md:grid-cols-2 lg:grid-cols-1">
          <PublicRequestState error={dashboard.error} onRetry={() => void dashboard.mutate().catch(() => undefined)} />
          {dashboard.data && <ReadingSummary data={dashboard.data} />}
          {favoriteTags.length > 0 && (
            <section className={panel}>
              <h2 className="mb-4 flex items-center gap-2 text-base font-bold"><TagOutlined aria-hidden className="text-primary-ink" />{dict.myPosts.savedTopics}</h2>
              <div className="flex flex-wrap gap-2">
                {favoriteTags.map(tag => <Link key={tag} href={`/tim-kiem?tag=${encodeURIComponent(tag)}`}
                  className="rounded-full bg-(--surface-muted)! px-3 py-2 text-sm font-medium wrap-anywhere text-primary-ink! hover:underline">#{tag}</Link>)}
              </div>
            </section>
          )}
          <section className={panel}>
            <div className="mb-3 flex flex-wrap items-center justify-between gap-x-2">
              <h2 className="flex items-center gap-2 text-base font-bold"><BulbFilled aria-hidden className="text-amber-500!" />{dict.myPosts.recommendations}</h2>
              <ViewAll href="/posts" />
            </div>
            <PublicRequestState error={recommendations.error} loading={waiting} onRetry={() => void recommendations.mutate().catch(() => undefined)} />
            {!waiting && !recommendations.error && !suggested.length && <p className="text-sm text-text-secondary">{dict.myPosts.noSuggestions}</p>}
            <div className="divide-y divide-(--border-subtle)">
              {suggested.map(post => <LibraryPost compact key={post.id} post={post} {...bookmarkProps(post.numericId)} />)}
            </div>
          </section>
        </aside>
      </div>
    </>
  );
}
