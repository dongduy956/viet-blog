import { useEffect, useRef } from "react";
import { CloseOutlined, HistoryOutlined, RiseOutlined, SearchOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { useRecentSearches } from "@/hooks/useRecentSearches";

interface SearchBannerProps {
  query: string;
  suggestions: string[];
  onSearch: (value: string) => void;
}

export function SearchBanner({ query, suggestions, onSearch }: SearchBannerProps) {
  const { dict } = useLanguage();
  const { keywords, clear, remember } = useRecentSearches();
  const input = useRef<HTMLInputElement>(null);

  useEffect(() => {
    if (input.current) input.current.value = query;
    if (query) remember(query);
  }, [query, remember]);

  function search(value: string) {
    if (input.current) input.current.value = value.trim();
    onSearch(value.trim());
  }

  return (
    <section aria-labelledby="search-title">
      <div className="relative isolate overflow-hidden rounded-3xl border border-primary/10 bg-(--primary-light) px-4 py-5 sm:px-8 sm:py-7 lg:px-10 dark:bg-[#142b2b]">
        <div aria-hidden className="absolute top-0 right-0 -z-10 h-24 w-[42%] bg-[url('/images/search-landscape.svg')] bg-cover bg-right mask-l-from-35% mask-l-to-100% max-md:mask-b-from-40% max-md:mask-b-to-100% md:h-full md:w-[56%] md:mask-l-from-45% lg:mask-l-from-55% dark:opacity-60" />
        <div className="md:w-[63%] lg:w-[60%]">
          <h1 id="search-title" className="text-2xl font-bold tracking-tight text-[#153f38] max-[360px]:text-xl sm:text-[2rem] sm:leading-tight dark:text-white">
            {dict.search.title}
          </h1>
          <form
            role="search"
            onSubmit={event => { event.preventDefault(); search(input.current?.value ?? ""); }}
            className="mt-4 flex items-center gap-1 rounded-2xl border border-primary/20 bg-(--surface-card) p-1.5 pl-3 shadow-[0_3px_10px_rgba(23,70,58,0.06)] focus-within:ring-2 focus-within:ring-primary sm:gap-2 sm:pl-5 dark:focus-within:ring-emerald-400"
          >
            <SearchOutlined aria-hidden className="hidden! text-xl text-primary sm:inline-flex! dark:text-emerald-300" />
            <input
              ref={input} type="search" name="q" aria-label={dict.search.title} autoComplete="off"
              placeholder={dict.search.placeholder} defaultValue={query}
              onKeyDown={event => { if (event.key === "Escape" && !event.nativeEvent.isComposing) search(""); }}
              className="peer h-11 min-w-0 flex-1 bg-transparent text-base outline-none placeholder:text-slate-500 dark:placeholder:text-slate-400 [&::-webkit-search-cancel-button]:hidden"
            />
            <button type="button" aria-label={dict.search.clearQuery} onClick={() => { search(""); input.current?.focus(); }}
              className="grid size-11 cursor-pointer place-items-center rounded-full text-sm text-slate-500 hover:bg-(--surface-muted) peer-placeholder-shown:hidden dark:text-slate-300">
              <CloseOutlined aria-hidden />
            </button>
            <button type="submit" aria-label={dict.common.search}
              className="flex h-11 min-w-11 cursor-pointer items-center justify-center rounded-xl bg-primary px-3 font-semibold text-white transition-colors hover:bg-(--primary-hover) active:bg-(--primary-active) sm:px-7">
              <SearchOutlined aria-hidden className="text-lg sm:hidden!" />
              <span className="hidden text-sm sm:inline">{dict.common.search}</span>
            </button>
          </form>
          {suggestions.length > 0 && (
            <div className="mt-3 flex flex-wrap items-center gap-2 text-[13px] text-primary dark:text-emerald-200">
              <span className="mr-1 inline-flex items-center gap-1.5 font-semibold">
                <RiseOutlined aria-hidden className="text-base max-[360px]:hidden!" />{dict.search.relatedKeywords}
              </span>
              {suggestions.slice(0, 5).map((word, index) => (
                <button type="button" key={word} onClick={() => search(word)}
                  className={`min-h-8 max-w-full cursor-pointer truncate rounded-full border border-primary/15 bg-white/65 px-3 font-medium transition-colors hover:border-primary/40 hover:bg-white dark:border-emerald-300/20 dark:bg-black/15 dark:hover:bg-black/30 ${index >= 3 ? "hidden lg:inline-block" : index === 2 ? "hidden min-[420px]:inline-block" : ""}`}>
                  #{word}
                </button>
              ))}
            </div>
          )}
        </div>
      </div>
      {keywords.length > 0 && (
        <div className="mt-3 flex flex-wrap items-center gap-x-3 gap-y-1 text-sm text-slate-600 dark:text-slate-300">
          <span className="inline-flex items-center gap-2 font-medium"><HistoryOutlined aria-hidden />{dict.search.recentHistory}</span>
          {keywords.map(word => (
            <button key={word} type="button" onClick={() => search(word)} className="max-w-44 cursor-pointer truncate rounded-lg bg-(--surface-muted) px-3 py-2 hover:underline">{word}</button>
          ))}
          <button type="button" onClick={clear} className="cursor-pointer py-2 text-primary hover:underline dark:text-emerald-300">{dict.search.clearHistory}</button>
        </div>
      )}
    </section>
  );
}
