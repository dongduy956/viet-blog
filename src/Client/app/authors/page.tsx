"use client";

import { Suspense, useRef, useState } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { App } from "antd";
import { CloseOutlined, SearchOutlined, TeamOutlined } from "@ant-design/icons";
import { FilterSelect } from "@/components/public/FilterSelect";
import { PublicHeader } from "@/components/public/PublicHeader";
import { PublicFooter } from "@/components/public/PublicFooter";
import { NewsletterWidget } from "@/components/public/NewsletterWidget";
import { InfiniteScrollTrigger } from "@/components/public/InfiniteScrollTrigger";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { usePublicContentOverview } from "@/services/publicContentService";
import { useAuthorDirectory, useFollowingUserIds, useFollowUser, useUnfollowUser } from "@/services/userService";
import { useAuthSession } from "@/hooks/useAuthSession";
import { useLanguage } from "@/contexts/LanguageContext";
import { AuthorCard } from "./AuthorCard";

function normalize(value: string) {
  return value.trim().toLowerCase().normalize("NFD").replace(/\p{M}/gu, "").replace(/đ/g, "d").replace(/\s+/g, " ");
}

function setFilters(values: Record<string, string>) {
  const url = new URL(window.location.href);
  for (const [key, value] of Object.entries(values)) {
    if (value) url.searchParams.set(key, value);
    else url.searchParams.delete(key);
  }
  if (url.href !== window.location.href) window.history.replaceState(null, "", url);
}

function Directory() {
  const { dict, locale } = useLanguage();
  const params = useSearchParams();
  const slug = params.get("category") || "";
  const sort = params.get("sort") === "views" ? "views" : "";
  const [query, setQuery] = useState(params.get("q") || "");
  const [visible, setVisible] = useState(12);
  const input = useRef<HTMLInputElement>(null);
  const { message } = App.useApp();
  const router = useRouter();
  const { user, isAuthenticated, isSessionLoading } = useAuthSession();
  const following = useFollowingUserIds(isAuthenticated);
  const followingIds = new Set(following.data?.userIds ?? []);
  const { trigger: follow } = useFollowUser();
  const { trigger: unfollow } = useUnfollowUser();
  const [countChanges, setCountChanges] = useState<Record<number, number>>({});

  const overview = usePublicContentOverview(slug ? { categorySlug: slug } : undefined);
  const categories = overview.data?.categories ?? [];
  const stats = [...(overview.data?.authors ?? [])].sort((a, b) =>
    sort ? (b.viewCount ?? 0) - (a.viewCount ?? 0) : (b.postCount ?? 0) - (a.postCount ?? 0));
  const statistics = new Map(stats.map(item => [item.authorId, item]));
  const directory = useAuthorDirectory(stats.map(item => item.authorId));
  const term = normalize(query);
  const matches = directory.authors.filter(author => !term ||
    normalize(author.displayName || "").includes(term) || normalize("@" + author.username).includes(term));
  const items = matches.slice(0, visible);
  const loading = overview.isLoading || (directory.loading && !items.length);
  const error = overview.error ?? (!items.length ? directory.error : undefined);
  const category = categories.find(item => item.slug === slug);
  const count = term ? matches.length : directory.hasMore ? stats.length : directory.authors.length;

  function update(values: Record<string, string>) {
    if ("q" in values) setQuery(values.q);
    setVisible(12);
    setFilters(values);
  }

  function clearSearch() {
    update({ q: "" });
    input.current?.focus();
  }

  async function toggleFollow(id: number) {
    if (!isAuthenticated) {
      router.push("/login?returnUrl=" + encodeURIComponent(window.location.pathname + window.location.search));
      return;
    }
    const remove = followingIds.has(id);
    try {
      if (remove) await unfollow(id);
      else await follow(id);
      await following.mutate(current => {
        const ids = new Set(current?.userIds ?? []);
        if (remove) ids.delete(id);
        else ids.add(id);
        return { userIds: Array.from(ids) };
      }, { revalidate: false });
      setCountChanges(current => ({ ...current, [id]: (current[id] ?? 0) + (remove ? -1 : 1) }));
    } catch {
      message.error(dict.common.followError);
    }
  }

  return (
    <main className="mx-auto w-full min-w-0 max-w-7xl flex-1 space-y-6 px-4 py-5 sm:space-y-8 sm:px-6 sm:py-8">
      <header className="relative isolate overflow-hidden rounded-3xl border border-primary/10 bg-(--primary-light) px-5 py-6 sm:px-8 sm:py-7 lg:px-10 dark:bg-[#142b2b]">
        <div aria-hidden className="absolute inset-y-0 right-0 -z-10 hidden w-[43%] bg-[url('/images/authors-desk.svg')] bg-contain bg-center bg-no-repeat md:block lg:right-6 dark:opacity-90" />
        <h1 className="text-[26px] leading-tight font-bold tracking-tight text-[#153f38] sm:text-[32px] dark:text-white">{dict.authors.title}</h1>
        <p className="mt-2 text-sm leading-relaxed text-text-secondary md:w-[55%] sm:text-[15px]">{dict.authors.subtitle}</p>
        <div role="search" className="mt-5 flex h-12 items-center gap-3 rounded-2xl border border-primary/20 bg-(--surface-card) pr-1 pl-4 shadow-2xs focus-within:ring-2 focus-within:ring-primary-ink md:w-[52%] lg:max-w-md">
          <SearchOutlined aria-hidden className="text-lg text-primary-ink" />
          <input ref={input} type="search" value={query} aria-label={dict.authors.search} placeholder={dict.authors.search}
            onChange={event => update({ q: event.target.value })}
            onKeyDown={event => { if (event.key === "Escape") clearSearch(); }}
            className="min-w-0 flex-1 bg-transparent text-base outline-none placeholder:text-text-secondary [&::-webkit-search-cancel-button]:hidden" />
          {query && <button type="button" onClick={clearSearch} aria-label={dict.search.clearQuery}
            className="grid size-11 cursor-pointer place-items-center rounded-full text-text-secondary hover:text-primary-ink"><CloseOutlined aria-hidden /></button>}
        </div>
      </header>

      <section aria-labelledby="authors-title" className="space-y-5">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="flex min-w-0 items-center gap-3">
            <h2 id="authors-title" className="flex min-w-0 items-center gap-2.5 text-xl font-bold tracking-tight wrap-anywhere sm:text-2xl">
              <span aria-hidden className="h-5 w-1.5 shrink-0 rounded-full bg-primary-ink" />
              {term ? dict.search.results : category?.name ?? dict.authors.all}
            </h2>
            {!loading && !error && <span role="status" className="rounded-full bg-(--primary-light) px-3 py-1 text-sm font-semibold text-primary-ink tabular-nums">
              {count.toLocaleString(locale)}{term && directory.hasMore ? "+" : ""} <span className="sr-only">{dict.common.authors}</span>
            </span>}
          </div>
          <div className="flex min-w-0 gap-2 max-sm:w-full max-[425px]:flex-col sm:gap-3">
            <FilterSelect label={dict.search.categoryFilter} value={slug} className="max-sm:flex-1 sm:w-52"
              onChange={value => update({ category: value })}
              options={[
                { value: "", label: dict.categories.allTopics },
                ...categories.map(item => ({ value: item.slug, label: item.name })),
              ]} />
            <FilterSelect label={dict.search.sortFilter} value={sort} className="max-sm:flex-1 sm:w-48"
              onChange={value => update({ sort: value })}
              options={[
                { value: "", label: dict.authors.mostPosts },
                { value: "views", label: dict.authors.mostViews },
              ]} />
          </div>
        </div>
        <PublicRequestState error={error} onRetry={() => overview.error ? void overview.mutate().catch(() => undefined) : directory.retry()} />
        {!loading && !error && !items.length && !directory.hasMore && (
          <div role="status" className="rounded-2xl border border-(--border-subtle) bg-(--surface-card) px-5 py-14 text-center">
            <TeamOutlined aria-hidden className="text-3xl text-primary-ink" />
            <p className="mt-3 text-lg font-semibold">{!term && slug ? dict.authors.empty : dict.authors.noResults}</p>
            {(term || slug) && <button type="button" onClick={() => update({ q: "", category: "" })}
              className="mt-4 min-h-11 cursor-pointer rounded-full bg-primary px-5 text-sm font-semibold text-white hover:bg-(--primary-hover)">
              {dict.authors.all}
            </button>}
          </div>
        )}
        <div className="grid grid-cols-1 gap-5 sm:grid-cols-2 lg:grid-cols-3 xl:gap-6">
          {loading && <>
            <span className="sr-only" role="status">{dict.common.loadingData}</span>
            {Array.from({ length: 6 }, (_, i) => <div key={i} aria-hidden className="h-72 rounded-2xl bg-(--surface-muted) motion-safe:animate-pulse" />)}
          </>}
          {items.map(profile => {
            const author = statistics.get(profile.id);
            if (!author) return null;
            return (
              <AuthorCard key={profile.id} stats={author}
                profile={{ ...profile, followerCount: Math.max(0, (profile.followerCount ?? 0) + (countChanges[profile.id] ?? 0)) }}
                following={isAuthenticated && followingIds.has(profile.id)}
                canFollow={!isAuthenticated || user?.id !== profile.id}
                disabled={isSessionLoading || (isAuthenticated && following.isLoading)}
                onFollow={toggleFollow} />
            );
          })}
        </div>
        {!error && <InfiniteScrollTrigger hasMore={matches.length > visible || directory.hasMore} loading={directory.loading && !loading}
          error={directory.error} onLoadMore={() => {
            if (directory.loading) return;
            if (directory.error) directory.retry();
            else if (matches.length > visible) setVisible(current => current + 12);
            else directory.loadMore();
          }} />}
      </section>
      <NewsletterWidget className="mx-auto max-w-xl bg-(--primary-light)!" />
    </main>
  );
}

export default function AuthorsListPage() {
  return (
    <div className="flex min-h-screen flex-col bg-background text-foreground">
      <PublicHeader />
      <Suspense fallback={<main className="min-h-screen flex-1" />}>
        <Directory />
      </Suspense>
      <PublicFooter />
    </div>
  );
}
