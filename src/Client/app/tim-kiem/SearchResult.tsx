import { MediaImage } from "@/components/common/MediaImage";
import Link from "next/link";
import { useState } from "react";
import { ClockCircleOutlined, EyeOutlined, LoadingOutlined } from "@ant-design/icons";
import { BookmarkIcon } from "@/components/common/BookmarkIcon";
import { useLanguage } from "@/contexts/LanguageContext";
import { getFallbackCover, type PublicPostView } from "@/libs/publicContent";

interface SearchResultProps {
  post: PublicPostView;
  grid: boolean;
  saved: boolean;
  onSave: (id: number) => Promise<void>;
}

export function SearchResult({ post, grid, saved, onSave }: SearchResultProps) {
  const { dict, locale } = useLanguage();
  const [failedCover, setFailedCover] = useState("");
  const [saving, setSaving] = useState(false);
  const { author, category, publishedAt, readingTimeMinutes, views, coverImage } = post;
  const saveLabel = saved ? dict.common.unsavePost : dict.common.savePost;
  const href = `/posts/${post.slug}`;

  return (
    <article className={`group relative flex min-w-0 flex-col gap-4 rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-4 shadow-2xs transition-[border-color,box-shadow] hover:border-primary/35 hover:shadow-sm focus-within:border-primary ${grid ? "" : "sm:flex-row sm:gap-5"}`}>
      <div className={`relative aspect-[2/1] shrink-0 overflow-hidden rounded-xl bg-(--surface-muted) ${grid ? "" : "sm:aspect-auto sm:min-h-40 sm:w-[28%]"}`}>
        <MediaImage
          fill alt=""
          sizes={grid ? "(min-width: 640px) 50vw, 100vw" : "(min-width: 640px) 28vw, 100vw"}
          src={coverImage === getFallbackCover(post.numericId) || coverImage === failedCover ? "/images/search-book.svg" : coverImage}
          onError={() => setFailedCover(coverImage)}
          className="object-cover motion-safe:transition-transform motion-safe:duration-300 motion-safe:group-hover:scale-[1.03]"
        />
      </div>

      <div className="flex min-w-0 flex-1 flex-col">
        <div className="flex min-h-6 items-center gap-3 pr-8 text-xs">
          <span className="truncate rounded-md bg-(--primary-light) px-2.5 py-1 font-semibold text-primary dark:text-emerald-300">
            {category.name || dict.common.uncategorized}
          </span>
          <span className="shrink-0 text-slate-500 dark:text-slate-400">{publishedAt}</span>
        </div>
        <h3 className="mt-2 text-lg leading-snug font-bold tracking-[-0.015em] transition-colors group-hover:text-primary sm:text-xl dark:group-hover:text-emerald-300">
          <Link href={href} className="line-clamp-2 wrap-anywhere after:absolute after:inset-0 after:rounded-2xl focus-visible:outline-none focus-visible:after:ring-2 focus-visible:after:ring-primary">
            {post.title}
          </Link>
        </h3>
        {post.summary && (
          <p className="mt-1.5 line-clamp-2 text-sm leading-relaxed wrap-anywhere text-slate-600 dark:text-slate-300">{post.summary}</p>
        )}
        <div className="mt-auto flex flex-wrap items-center gap-x-4 gap-y-2 pt-3 text-xs text-slate-500 dark:text-slate-400">
          {author.name && (
            <Link href={`/authors/${author.username || post.authorId}`} className="relative flex min-w-0 items-center gap-2">
              <MediaImage src={author.avatar} width={24} height={24} alt="" className="size-6 shrink-0 rounded-full object-cover" />
              <span className="truncate font-semibold text-slate-700 hover:underline dark:text-slate-200">{author.name}</span>
            </Link>
          )}
          <span className="inline-flex items-center gap-1.5"><ClockCircleOutlined aria-hidden />{readingTimeMinutes} {dict.common.minRead}</span>
          <span className="inline-flex items-center gap-1.5"><EyeOutlined aria-hidden className="text-sm" />{views.toLocaleString(locale)} <span className="sr-only">{dict.common.views}</span></span>
        </div>
      </div>
      <button
        type="button" title={saveLabel} aria-label={saveLabel} aria-pressed={saved} disabled={saving}
        onClick={async () => {
          setSaving(true);
          try { await onSave(post.numericId); } finally { setSaving(false); }
        }}
        className={`absolute top-5 right-5 grid size-11 cursor-pointer place-items-center rounded-full bg-(--surface-card) shadow-sm transition-colors hover:bg-(--primary-light) hover:text-primary disabled:cursor-wait dark:hover:text-emerald-300 ${grid ? "" : "sm:top-1.5 sm:right-1.5 sm:shadow-none"} ${saved ? "text-primary dark:text-emerald-300" : "text-slate-500 dark:text-slate-400"}`}
      >
        {saving ? <LoadingOutlined /> : <BookmarkIcon filled={saved} className="size-[18px]" />}
      </button>
    </article>
  );
}
