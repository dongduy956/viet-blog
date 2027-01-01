"use client";

import { useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { App } from "antd";
import { AppstoreOutlined, MoreOutlined } from "@ant-design/icons";
import { topicStyle } from "@/components/public/topicStyle";
import { PublicHeader } from "@/components/public/PublicHeader";
import { PublicFooter } from "@/components/public/PublicFooter";
import { ArticleCard, MostRead, Spotlight, ViewAll } from "@/components/public/HomeStories";
import { NewsletterWidget } from "@/components/public/NewsletterWidget";
import { TrendingTagsWidget } from "@/components/public/TrendingTagsWidget";
import { FeaturedAuthorsWidget } from "@/components/public/FeaturedAuthorsWidget";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { usePosts, useSavedPostIds, useSavePost, useUnsavePost } from "@/services/postService";
import { usePublicContentOverview } from "@/services/publicContentService";
import { usePublicPostViews } from "@/hooks/usePublicPostViews";
import { useAuthSession } from "@/hooks/useAuthSession";
import { useLanguage } from "@/contexts/LanguageContext";

export default function HomePage() {
  const { dict } = useLanguage();
  const { message } = App.useApp();
  const [topic, setTopic] = useState("");
  const router = useRouter();
  const { isAuthenticated } = useAuthSession();
  const { data: saved, mutate: refreshSaved } = useSavedPostIds(isAuthenticated);
  const { trigger: save } = useSavePost();
  const { trigger: unsave } = useUnsavePost();
  const savedIds = new Set(isAuthenticated ? saved?.postIds : []);
  const { data: overview } = usePublicContentOverview();
  const categories = (overview?.categories ?? [])
    .filter(category => !category.parentId && category.postCount > 0)
    .sort((a, b) => b.postCount - a.postCount)
    .slice(0, 8);

  const featured = usePosts({ limit: 3, isFeatured: true, sortBy: "popular" });
  const popular = usePosts({ limit: 6, sortBy: "popular" });
  const recent = usePosts({ limit: 12, sortBy: "newest" });
  const filtered = usePosts({ limit: 6, sortBy: "newest", categorySlug: topic }, undefined, Boolean(topic));
  const feed = topic ? filtered : recent;

  const highlights = featured.data?.posts ?? [];
  const latest = recent.data?.posts ?? [];
  const lead = highlights.length ? highlights : latest.slice(0, 1);
  const shown = new Set(lead.map(post => post.id));
  const mostRead = (popular.data?.posts ?? []).filter(post => !shown.has(post.id)).slice(0, 3);
  mostRead.forEach(post => shown.add(post.id));
  const articles = topic ? (filtered.data?.posts ?? []) : latest.filter(post => !shown.has(post.id)).slice(0, 6);

  // Resolve covers and author profiles together across all visible sections.
  const loading = featured.isLoading || popular.isLoading || recent.isLoading;
  const views = usePublicPostViews(loading ? [] : [...lead, ...mostRead, ...articles]);
  const stories = views.slice(0, lead.length);
  const popularPosts = views.slice(lead.length, lead.length + mostRead.length);
  const newPosts = views.slice(lead.length + mostRead.length);

  async function toggleSave(id: number) {
    if (!isAuthenticated) {
      router.push("/login?returnUrl=" + encodeURIComponent(window.location.pathname));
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

  const chip = "inline-flex min-h-11 shrink-0 cursor-pointer items-center justify-center gap-2 rounded-full border px-4 text-sm font-medium whitespace-nowrap transition-colors focus-visible:outline-offset-[-3px] aria-pressed:border-primary aria-pressed:bg-primary aria-pressed:text-white";
  const neutral = "border-(--border-subtle) bg-(--surface-card) text-text-secondary hover:border-primary/40 hover:text-primary-ink";

  return (
    <div className="flex min-h-screen flex-col bg-background text-foreground">
      <PublicHeader />
      <main className="mx-auto w-full max-w-7xl flex-1 space-y-8 px-4 py-5 sm:space-y-10 sm:px-6 sm:py-8">
        {loading ? (
          <div role="status" className="min-h-[360px] rounded-3xl bg-(--surface-muted) motion-safe:animate-pulse lg:min-h-[456px]">
            <span className="sr-only">{dict.common.loadingData}</span>
          </div>
        ) : (stories.length > 0 || popularPosts.length > 0) && (
          <div className={`grid grid-cols-1 gap-7 lg:gap-8 xl:gap-10 ${stories.length && popularPosts.length ? "lg:grid-cols-[1.62fr_1fr]" : ""}`}>
            {stories.length > 0 && <Spotlight stories={stories} savedIds={savedIds} onSave={toggleSave} />}
            {popularPosts.length > 0 && <MostRead posts={popularPosts} />}
          </div>
        )}

        <section aria-labelledby="latest-title" className="space-y-4 sm:space-y-5">
          <div className="flex items-center justify-between gap-3">
            <h2 id="latest-title" className="flex items-center gap-3 text-2xl font-bold tracking-tight sm:text-[28px]">
              <span aria-hidden className="h-6 w-1.5 rounded-full bg-primary-ink" />{dict.home.newArticles}
            </h2>
            <ViewAll href={topic ? `/categories/${topic}` : "/posts"} />
          </div>
          {categories.length > 0 && (
            <div className="flex items-center gap-2">
              <div role="group" aria-label={dict.nav.categories} className="flex min-w-0 flex-1 gap-2 overflow-x-auto py-0.5 sm:gap-2.5">
                <button type="button" aria-pressed={!topic} onClick={() => setTopic("")} className={`${chip} ${neutral}`}>
                  <AppstoreOutlined aria-hidden className="text-base" />{dict.common.all}
                </button>
                {categories.map(category => {
                  const { Icon } = topicStyle(category.name);
                  return (
                    <button key={category.id} type="button" aria-pressed={topic === category.slug} onClick={() => setTopic(category.slug)}
                      className={`${chip} ${neutral}`}>
                      <Icon aria-hidden className="text-base" />{category.name}
                    </button>
                  );
                })}
              </div>
              <Link href="/categories" aria-label={dict.home.viewAllCategories} title={dict.home.viewAllCategories}
                className="grid size-11 shrink-0 place-items-center rounded-full border border-(--border-subtle) bg-(--surface-card) text-lg text-foreground! hover:bg-(--primary-light)">
                <MoreOutlined aria-hidden />
              </Link>
            </div>
          )}
          <PublicRequestState loading={loading || feed.isLoading} error={feed.error}
            empty={!newPosts.length && (Boolean(topic) || !views.length)}
            onRetry={() => void feed.mutate().catch(() => undefined)} />
          {newPosts.length > 0 && (
            <div className="grid grid-cols-1 gap-5 sm:grid-cols-2 lg:grid-cols-3 xl:gap-6">
              {newPosts.map(post => <ArticleCard key={post.id} post={post} saved={savedIds.has(post.numericId)} onSave={toggleSave} />)}
            </div>
          )}
        </section>

        <aside className="grid grid-cols-1 gap-5 sm:grid-cols-2 lg:grid-cols-3 xl:gap-6">
          <FeaturedAuthorsWidget limit={4} />
          <TrendingTagsWidget tagClassName="bg-(--surface-muted)! text-sm text-primary-ink! hover:underline" />
          <NewsletterWidget className="bg-(--primary-light)! sm:col-span-2 lg:col-span-1" />
        </aside>
      </main>
      <PublicFooter />
    </div>
  );
}
