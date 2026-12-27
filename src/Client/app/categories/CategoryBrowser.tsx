import { useRef, useState } from "react";
import { ArrowRightOutlined, CloseOutlined, DownOutlined, SearchOutlined, UpOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { topicStyle } from "@/components/public/topicStyle";
import type { PublicContentOverview } from "@/services/publicContentService";

function normalize(value: string) {
  return value.trim().toLowerCase().normalize("NFD").replace(/\p{M}/gu, "").replace(/đ/g, "d").replace(/\s+/g, " ");
}

export function CategoryBrowser({ overview, selected, onSelect }: {
  overview?: PublicContentOverview;
  selected: string;
  onSelect: (slug: string) => void;
}) {
  const { dict, locale } = useLanguage();
  const [query, setQuery] = useState("");
  const [expanded, setExpanded] = useState(false);
  const input = useRef<HTMLInputElement>(null);
  const categories = overview?.categories ?? [];
  const terms = normalize(query);
  const popular = categories.filter(item => !item.parentId && item.postCount > 0)
    .sort((a, b) => b.postCount - a.postCount).slice(0, 8);
  const showAll = expanded || !popular.length;
  const items = terms
    ? categories.filter(item => normalize(item.name).includes(terms))
    : showAll ? [...categories].sort((a, b) => a.name.localeCompare(b.name, locale)) : popular;

  function clear() {
    setQuery("");
    input.current?.focus();
  }

  return (
    <>
      <header className="relative isolate overflow-hidden rounded-3xl border border-primary/10 bg-(--primary-light) px-5 py-6 sm:px-8 sm:py-7 lg:px-10 dark:bg-[#142b2b]">
        <div aria-hidden className="absolute top-0 right-0 -z-10 h-28 w-[45%] bg-[url('/images/search-landscape.svg')] bg-cover bg-right mask-l-from-15% mask-l-to-95% max-md:mask-b-from-20% max-md:mask-b-to-100% max-[420px]:opacity-20! md:h-full md:w-[56%] md:mask-l-from-45% dark:opacity-60" />
        <h1 className="text-[25px] leading-tight font-bold tracking-tight text-[#153f38] sm:text-[32px] dark:text-white">{dict.categories.directory}</h1>
        <div className="mt-2 flex min-h-5 flex-wrap items-center gap-x-2 gap-y-1 text-[13px] text-text-secondary sm:gap-x-3 sm:text-sm">
          {overview && <>
            <span>{categories.length.toLocaleString(locale)} {dict.nav.categories.toLowerCase()}</span>
            <span aria-hidden>·</span>
            <span>{(overview.totalPosts ?? 0).toLocaleString(locale)} {dict.common.posts}</span>
            <span aria-hidden>·</span>
            <span>{(overview.totalAuthors ?? 0).toLocaleString(locale)} {dict.common.authors}</span>
          </>}
        </div>
        <form role="search" aria-label={dict.categories.search}
          onSubmit={event => { event.preventDefault(); if (items.length && terms) onSelect(items[0].slug); }}
          className="mt-5 flex h-12 items-center gap-3 rounded-2xl border border-primary/20 bg-(--surface-card) px-4 pr-1 shadow-2xs focus-within:ring-2 focus-within:ring-primary-ink md:w-[52%] lg:max-w-md">
          <SearchOutlined aria-hidden className="text-lg text-primary-ink" />
          <input id="category-search" ref={input} type="search" autoComplete="off" value={query}
            aria-label={dict.categories.search} placeholder={dict.categories.search}
            onChange={event => setQuery(event.target.value)}
            onKeyDown={event => { if (event.key === "Escape") clear(); }}
            className="min-w-0 flex-1 scroll-mt-32 bg-transparent text-base outline-none placeholder:text-text-secondary [&::-webkit-search-cancel-button]:hidden" />
          {query && <button type="button" aria-label={dict.search.clearQuery} onClick={clear}
            className="grid size-11 cursor-pointer place-items-center rounded-full text-text-secondary hover:text-primary-ink"><CloseOutlined aria-hidden /></button>}
        </form>
      </header>

      {categories.length > 0 && (
        <section aria-labelledby="topics-title">
          <div className="mb-3 flex flex-wrap items-center justify-between gap-x-3 sm:mb-4">
            <h2 id="topics-title" className="flex items-center gap-2.5 text-xl font-bold tracking-tight sm:text-2xl">
              <span aria-hidden className="h-5 w-1.5 rounded-full bg-primary-ink" />
              {terms ? dict.categories.matches : showAll ? dict.categories.allTopics : dict.categories.popularTopics}
            </h2>
            {terms ? (
              <span role="status" className="text-sm font-medium text-text-secondary">{items.length} {dict.nav.categories.toLowerCase()}</span>
            ) : popular.length > 0 && categories.length > popular.length && (
              <button type="button" aria-expanded={expanded} aria-controls="topics-grid" onClick={() => setExpanded(!expanded)}
                className="inline-flex min-h-11 cursor-pointer items-center gap-2 text-sm font-semibold text-primary-ink hover:underline">
                {expanded ? dict.categories.collapse : dict.common.viewAll}
                {expanded ? <UpOutlined aria-hidden className="text-xs" /> : <DownOutlined aria-hidden className="text-xs" />}
              </button>
            )}
          </div>
          <div id="topics-grid" className="grid grid-cols-2 gap-3 md:grid-cols-3 lg:grid-cols-4 lg:gap-4">
            {items.map(item => {
              const { Icon, tone } = topicStyle(item.name);
              return (
                <button key={item.id} type="button" aria-pressed={item.slug === selected} aria-controls="category-feed"
                  onClick={() => onSelect(item.slug)}
                  className="group relative flex min-w-0 cursor-pointer flex-col items-start gap-2.5 rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-3 text-left shadow-2xs transition-colors hover:border-primary/50 aria-pressed:border-primary-ink aria-pressed:bg-(--primary-light) sm:flex-row sm:items-center sm:gap-3 sm:p-4 xl:gap-4 xl:p-5">
                  <span className={`grid size-10 shrink-0 place-items-center rounded-xl text-xl sm:size-11 xl:size-12 xl:rounded-2xl xl:text-[23px] ${tone}`}><Icon aria-hidden /></span>
                  <span className="min-w-0 flex-1">
                    <span className="block text-[15px] leading-snug font-bold wrap-anywhere group-hover:text-primary-ink sm:text-base">{item.name}</span>
                    <span className="mt-1 block text-[13px] text-text-secondary">{(item.postCount ?? 0).toLocaleString(locale)} {dict.common.posts}</span>
                  </span>
                  <ArrowRightOutlined aria-hidden className="text-sm text-text-secondary group-hover:text-primary-ink max-sm:absolute max-sm:top-6 max-sm:right-4" />
                </button>
              );
            })}
          </div>
          {!items.length && (
            <div role="status" className="rounded-2xl border border-(--border-subtle) bg-(--surface-card) px-5 py-8 text-center">
              <p>{dict.categories.noMatches}</p>
              <button type="button" onClick={clear} className="mt-2 min-h-11 cursor-pointer text-sm font-semibold text-primary-ink hover:underline">{dict.search.clearQuery}</button>
            </div>
          )}
        </section>
      )}
    </>
  );
}
