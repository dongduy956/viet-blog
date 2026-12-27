import { useEffect, useRef, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { ArrowRightOutlined, CloseOutlined, HistoryOutlined, RiseOutlined, SearchOutlined } from "@ant-design/icons";
import { Modal } from "antd";
import { useLanguage } from "@/contexts/LanguageContext";
import { useRecentSearches } from "@/hooks/useRecentSearches";
import { usePosts } from "@/services/postService";
import { usePublicContentOverview } from "@/services/publicContentService";

export function HeaderSearch({ open, onClose }: { open: boolean; onClose: () => void }) {
  const router = useRouter();
  const { dict } = useLanguage();
  const input = useRef<HTMLInputElement>(null);
  const [value, setValue] = useState("");
  const [keyword, setKeyword] = useState("");
  const query = value.trim();
  const { keywords, clear } = useRecentSearches();
  const { data: overview } = usePublicContentOverview(undefined, open);
  const suggestions = (overview?.tags ?? []).filter(tag => tag.postCount > 0).slice(0, 6);
  const ready = open && query.length >= 2 && query === keyword;
  const { data, isLoading, error, mutate } = usePosts(
    { search: keyword, limit: 5 }, { revalidateOnFocus: false, shouldRetryOnError: false }, ready,
  );

  useEffect(() => {
    if (!open) return;
    const timer = setTimeout(() => setKeyword(query), 300);
    return () => clearTimeout(timer);
  }, [open, query]);

  const href = query ? `/tim-kiem?q=${encodeURIComponent(query)}` : "/tim-kiem";

  return (
    <Modal
      title={dict.nav.commandPaletteTitle}
      open={open} onCancel={onClose} footer={null} closable={false} width={610} destroyOnHidden
      afterOpenChange={visible => {
        if (visible) input.current?.focus();
        else { setValue(""); setKeyword(""); }
      }}
      classNames={{ header: "sr-only", body: "p-0!" }}
      styles={{ container: { borderRadius: 22, padding: 0, overflow: "hidden" } }}
    >
      <form role="search" onSubmit={event => { event.preventDefault(); onClose(); router.push(href); }}
        className="flex items-center gap-3 border-b border-(--border-subtle) px-5 py-3 focus-within:border-primary">
        <SearchOutlined aria-hidden className="text-xl text-primary-ink" />
        <input ref={input} type="search" name="q" value={value} autoComplete="off" placeholder={dict.nav.searchPlaceholder}
          aria-label={dict.nav.commandPaletteTitle} onChange={event => setValue(event.target.value)}
          className="h-11 min-w-0 flex-1 bg-transparent text-base text-foreground outline-none placeholder:text-text-secondary [&::-webkit-search-cancel-button]:hidden" />
        <button type="button" aria-label={dict.common.close} onClick={onClose}
          className="grid size-11 cursor-pointer place-items-center rounded-full text-text-secondary hover:bg-(--surface-muted)">
          <CloseOutlined aria-hidden />
        </button>
      </form>
      <div className="max-h-[50dvh] overflow-y-auto p-4">
        {query.length < 2 ? (
          <div className="space-y-4 px-1 pb-1">
            {keywords.length > 0 && (
              <div>
                <div className="mb-2 flex items-center justify-between">
                  <h3 className="flex items-center gap-2 font-semibold"><HistoryOutlined aria-hidden />{dict.search.recentHistory}</h3>
                  <button type="button" className="cursor-pointer py-1 text-sm text-primary-ink hover:underline" onClick={clear}>{dict.search.clearHistory}</button>
                </div>
                <div className="flex flex-wrap gap-2">
                  {keywords.map(word => (
                    <Link key={word} href={`/tim-kiem?q=${encodeURIComponent(word)}`} onClick={onClose}
                      className="max-w-full truncate rounded-full bg-(--surface-muted)! px-3 py-2 text-foreground! hover:bg-(--primary-light)!">{word}</Link>
                  ))}
                </div>
              </div>
            )}
            {suggestions.length > 0 ? (
              <div>
                <h3 className="mb-3 flex items-center gap-2 font-semibold"><RiseOutlined aria-hidden />{dict.widgets.trendingTitle}</h3>
                <div className="flex flex-wrap gap-2">
                  {suggestions.map(tag => (
                    <button key={tag.id} type="button" onClick={() => { setValue(tag.name); input.current?.focus(); }}
                      className="max-w-full cursor-pointer truncate rounded-full bg-(--primary-light) px-3 py-2 text-primary-ink hover:underline">#{tag.name}</button>
                  ))}
                </div>
              </div>
            ) : <p className="text-text-secondary">{dict.nav.modalSearchHint}</p>}
          </div>
        ) : !ready || isLoading ? (
          <p role="status" className="py-8 text-center text-text-secondary">{dict.common.loadingData}</p>
        ) : error ? (
          <div role="alert" className="py-6 text-center">
            {dict.common.cannotLoadData}
            <button type="button" onClick={() => void mutate().catch(() => undefined)} className="ml-2 cursor-pointer text-primary-ink underline">{dict.common.retry}</button>
          </div>
        ) : !data?.posts?.length ? (
          <p role="status" className="py-8 text-center wrap-anywhere text-text-secondary">{dict.nav.modalNoResults} “{query}”</p>
        ) : data.posts.map(post => (
          <Link key={post.id} href={`/posts/${post.slug}`} onClick={onClose}
            className="flex items-center justify-between gap-4 rounded-xl p-3 hover:bg-(--primary-light) focus-visible:bg-(--primary-light)">
            <span className="min-w-0">
              <span className="block truncate text-[15px] font-semibold text-foreground">{post.title}</span>
              <span className="mt-1 block truncate text-xs text-text-secondary">
                {post.category?.name && `${post.category.name} · `}{Math.max(1, post.readingTimeMinutes ?? 1)} {dict.common.minRead}
              </span>
            </span>
            <ArrowRightOutlined aria-hidden />
          </Link>
        ))}
      </div>
      <Link href={href} onClick={onClose} className="flex min-h-14 items-center justify-between gap-3 border-t border-(--border-subtle) bg-(--surface-muted)! px-5 font-semibold text-primary-ink! hover:underline">
        {query ? dict.search.showResults : dict.search.title}<ArrowRightOutlined aria-hidden />
      </Link>
    </Modal>
  );
}
