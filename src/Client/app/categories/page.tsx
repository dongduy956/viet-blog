"use client";

import { Suspense } from "react";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { ArrowUpOutlined, ExportOutlined } from "@ant-design/icons";
import { PublicHeader } from "@/components/public/PublicHeader";
import { PublicFooter } from "@/components/public/PublicFooter";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { usePublicContentOverview } from "@/services/publicContentService";
import { useLanguage } from "@/contexts/LanguageContext";
import { CategoryBrowser } from "./CategoryBrowser";
import { CategoryFeed, categoryHref, changeFilter } from "./CategoryFeed";

function CategoryContent() {
  const { dict } = useLanguage();
  const params = useSearchParams();
  const slug = params.get("category") || "";
  const { data: overview, error: overviewError, mutate: retryOverview, isLoading: loadingTopics } = usePublicContentOverview();
  const categories = overview?.categories ?? [];
  const selected = categories.find(item => item.slug === slug);
  const parent = selected?.parentId ? categories.find(item => item.id === selected.parentId) : selected;
  const children = parent ? categories.filter(item => item.parentId === parent.id) : [];

  function selectTopic(value: string) {
    changeFilter("category", value);
    const feed = document.getElementById("category-feed");
    feed?.focus({ preventScroll: true });
    feed?.scrollIntoView({ block: "start" });
  }

  const chip = "min-h-11 max-w-full cursor-pointer rounded-full border border-(--border-subtle) bg-(--surface-card) px-4 text-sm font-medium wrap-anywhere text-text-secondary hover:border-primary/50 aria-pressed:border-primary aria-pressed:bg-primary aria-pressed:text-white";

  return (
    <main className="mx-auto w-full max-w-7xl flex-1 space-y-6 px-4 py-5 sm:space-y-8 sm:px-6 sm:py-8">
      <CategoryBrowser overview={overview} selected={slug} onSelect={selectTopic} />
      <PublicRequestState error={overview ? undefined : overviewError} onRetry={() => void retryOverview().catch(() => undefined)} />
      {loadingTopics && (
        <div role="status" className="grid grid-cols-2 gap-3 md:grid-cols-3 lg:grid-cols-4">
          <span className="sr-only">{dict.common.loadingData}</span>
          {Array.from({ length: 8 }, (_, i) => <span key={i} className="h-24 rounded-2xl bg-(--surface-muted) motion-safe:animate-pulse" />)}
        </div>
      )}

      <CategoryFeed slug={slug} onClearCategory={() => selectTopic("")} title={selected ? (
        <Link href={categoryHref(selected.slug, params)} title={dict.categories.viewTopic}
          className="text-inherit! hover:text-primary-ink! hover:underline">
          {selected.name} <ExportOutlined aria-hidden className="text-base text-primary-ink" />
        </Link>
      ) : slug || dict.posts.title}>
        {slug && (
          <div className="space-y-3">
            {selected?.description && <p className="text-[15px] leading-relaxed wrap-anywhere text-text-secondary">{selected.description}</p>}
            <div className="flex flex-wrap items-center gap-2">
              <button type="button" onClick={() => selectTopic("")} className={chip}>{dict.posts.title}</button>
              {parent && children.length > 0 && [parent, ...children].map(item => (
                <button type="button" key={item.id} aria-pressed={item.slug === slug} onClick={() => selectTopic(item.slug)} className={chip}>
                  {item.name}
                </button>
              ))}
              <button type="button" onClick={() => {
                const search = document.getElementById("category-search");
                search?.focus({ preventScroll: true });
                search?.scrollIntoView({ block: "start" });
              }}
                className="flex min-h-11 cursor-pointer items-center gap-2 px-2 text-sm font-semibold text-primary-ink hover:underline">
                <ArrowUpOutlined aria-hidden />{dict.categories.backToTopics}
              </button>
            </div>
          </div>
        )}
      </CategoryFeed>
    </main>
  );
}

export default function CategoryPage() {
  return (
    <div className="flex min-h-screen flex-col bg-background text-foreground">
      <PublicHeader />
      <Suspense fallback={<main className="min-h-screen flex-1" />}>
        <CategoryContent />
      </Suspense>
      <PublicFooter />
    </div>
  );
}
