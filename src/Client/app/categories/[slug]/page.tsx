"use client";

import { Suspense, use } from "react";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { ArrowLeftOutlined, FileTextOutlined, RightOutlined, TeamOutlined } from "@ant-design/icons";
import { PublicHeader } from "@/components/public/PublicHeader";
import { PublicFooter } from "@/components/public/PublicFooter";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { topicStyle } from "@/components/public/topicStyle";
import { useLanguage } from "@/contexts/LanguageContext";
import { usePublicContentOverview } from "@/services/publicContentService";
import { CategoryFeed, categoryHref } from "../CategoryFeed";

function CategoryDetail({ slug }: { slug: string }) {
  const { dict, locale } = useLanguage();
  const filters = useSearchParams();
  const { data, isLoading, error, mutate } = usePublicContentOverview({ categorySlug: slug });
  const categories = data?.categories ?? [];
  const category = categories.find(item => item.slug === slug);

  if (!category) {
    return (
      <div className="space-y-5 py-8 text-center">
        <PublicRequestState loading={isLoading} error={error} onRetry={() => void mutate().catch(() => undefined)} />
        {data && !error && <h1 className="text-2xl font-bold tracking-tight">{dict.categories.notFound}</h1>}
        {!isLoading && (
          <Link className="inline-flex min-h-11 items-center gap-2 rounded-full bg-primary! px-5 text-sm font-semibold text-white! hover:bg-(--primary-hover)!" href="/categories">
            <ArrowLeftOutlined aria-hidden />{dict.categories.allTopics}
          </Link>
        )}
      </div>
    );
  }

  const parent = category.parentId ? categories.find(item => item.id === category.parentId) : undefined;
  const root = parent ?? category;
  const topics = categories.filter(item => item.parentId === root.id);
  const { Icon, tone } = topicStyle(root.name);
  const crumbs = [
    { href: "/", name: dict.nav.home },
    { href: "/categories", name: dict.nav.categories },
    ...(parent ? [{ href: categoryHref(parent.slug, filters), name: parent.name }] : []),
  ];

  return (
    <>
      <nav aria-label={dict.categories.breadcrumbLabel} className="mb-3 sm:mb-4">
        <ol className="flex flex-wrap items-center gap-x-2 gap-y-1 text-[13px] text-text-secondary sm:gap-x-3 sm:text-sm">
          {crumbs.map((crumb, index) => (
            <li className={`min-w-0 items-center gap-3 ${index === crumbs.length - 1 ? "flex" : "hidden sm:flex"}`} key={crumb.href}>
              <Link href={crumb.href} className="flex min-h-11 items-center gap-2 wrap-anywhere text-inherit! hover:text-primary-ink! hover:underline">
                <ArrowLeftOutlined aria-hidden className="sm:hidden!" />{crumb.name}
              </Link>
              <RightOutlined aria-hidden className="shrink-0 text-[10px] max-sm:hidden!" />
            </li>
          ))}
          <li aria-current="page" className="hidden font-semibold wrap-anywhere text-primary-ink sm:block">{category.name}</li>
        </ol>
      </nav>

      <header className="relative isolate overflow-hidden rounded-3xl border border-primary/10 bg-(--primary-light) px-5 py-6 sm:px-8 sm:py-7 lg:px-10 lg:py-8 dark:bg-[#142b2b]">
        <div aria-hidden className="absolute inset-y-0 right-0 -z-10 hidden w-[42%] bg-[url('/images/category-hills.svg')] bg-contain bg-center bg-no-repeat md:block xl:right-4 dark:opacity-85" />
        <div className="md:w-[59%]">
          <div className="flex items-center gap-3.5">
            <span className={`grid size-11 shrink-0 place-items-center rounded-2xl text-[22px] sm:size-13 sm:text-[26px] ${tone}`}><Icon aria-hidden /></span>
            <h1 className="text-2xl leading-tight font-bold tracking-tight wrap-anywhere text-balance text-[#153f38] sm:text-[34px] dark:text-white">{category.name}</h1>
          </div>
          {category.description && <p className="mt-3 max-w-xl text-[15px] leading-relaxed wrap-anywhere text-text-secondary sm:text-base">{category.description}</p>}
          <div className="mt-4 flex flex-wrap items-center gap-x-5 gap-y-2 text-sm font-medium text-primary-ink">
            <span className="inline-flex items-center gap-2"><FileTextOutlined aria-hidden className="text-base" />{(data?.totalPosts ?? 0).toLocaleString(locale)} {dict.common.posts}</span>
            <span className="inline-flex items-center gap-2"><TeamOutlined aria-hidden className="text-base" />{(data?.totalAuthors ?? 0).toLocaleString(locale)} {dict.common.authors}</span>
          </div>
        </div>
      </header>

      {topics.length > 0 && (
        <nav aria-label={dict.categories.relatedTopics} className="mt-5 flex flex-wrap gap-2 sm:mt-6 sm:gap-2.5">
          {[root, ...topics].map(item => (
            <Link key={item.id} href={categoryHref(item.slug, filters)} aria-current={item.id === category.id ? "page" : undefined}
              className={`inline-flex min-h-11 max-w-full items-center rounded-full border px-4 py-2 text-sm font-medium wrap-anywhere transition-colors ${item.id === category.id
                ? "border-primary bg-primary! text-white!"
                : "border-(--border-subtle) bg-(--surface-card)! text-text-secondary! hover:border-primary/50 hover:text-primary-ink!"}`}>
              {item.id === root.id && !parent ? dict.posts.filterAll : item.name}
            </Link>
          ))}
        </nav>
      )}

      <div className="mt-6 sm:mt-7">
        <CategoryFeed detail slug={slug} />
      </div>
    </>
  );
}

export default function CategoryDetailPage({ params }: { params: Promise<{ slug: string }> }) {
  const { slug } = use(params);
  return (
    <div className="flex min-h-screen flex-col bg-background text-foreground">
      <PublicHeader />
      <main className="mx-auto w-full max-w-7xl flex-1 px-4 pt-2 pb-8 sm:px-6 sm:pt-3">
        <Suspense fallback={<div className="mt-5 h-48 rounded-3xl bg-(--surface-muted) motion-safe:animate-pulse" />}>
          <CategoryDetail slug={slug} />
        </Suspense>
      </main>
      <PublicFooter />
    </div>
  );
}
