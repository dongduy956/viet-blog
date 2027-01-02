import { useState } from "react";
import Link from "next/link";
import { MediaImage } from "@/components/common/MediaImage";
import { ArrowRightOutlined, CheckOutlined, ClockCircleOutlined, LoadingOutlined } from "@ant-design/icons";
import { BookmarkIcon } from "@/components/common/BookmarkIcon";
import { useLanguage } from "@/contexts/LanguageContext";
import { AVATAR_PLACEHOLDER, getFallbackCover, mapPublicAuthor, type PublicPostView } from "@/libs/publicContent";
import type { PublicUserProfileMessage } from "@/libs/api";

export function LibraryPost({ post, compact = false, eager = false, saved, disabled, pending, onSave }: {
  post: PublicPostView;
  compact?: boolean;
  eager?: boolean;
  saved: boolean;
  disabled: boolean;
  pending: boolean;
  onSave: (id: number) => void;
}) {
  const { dict } = useLanguage();
  const [failed, setFailed] = useState("");
  const cover = post.coverImage;
  const progress = Math.max(0, Math.min(100, post.progress));
  const label = saved ? dict.common.unsavePost : dict.common.savePost;

  return (
    <article className={`group relative flex min-w-0 ${compact
      ? "items-center gap-3 py-4 first:pt-0 last:pb-0"
      : "flex-col gap-4 rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-4 shadow-2xs transition-shadow hover:shadow-md sm:flex-row sm:gap-5 sm:p-5"}`}>
      <div className={`relative shrink-0 overflow-hidden bg-(--primary-light) ${compact
        ? "size-16 rounded-xl" : "aspect-[2.1] rounded-xl sm:aspect-auto sm:min-h-40 sm:w-[31%]"}`}>
        <MediaImage fill alt="" sizes={compact ? "64px" : "(min-width: 640px) 31vw, 100vw"} loading={eager ? "eager" : "lazy"}
          src={cover === failed || cover === getFallbackCover(post.numericId) ? "/images/search-book.svg" : cover}
          onError={() => setFailed(cover)} className="object-cover motion-safe:transition-transform motion-safe:duration-500 motion-safe:group-hover:scale-105" />
      </div>
      <div className="min-w-0 flex-1">
        {!compact && (
          <Link href={post.category.slug ? `/categories/${post.category.slug}` : "/categories"}
            className="relative z-10 mb-1.5 block w-fit max-w-full truncate text-[13px] font-semibold text-primary-ink! hover:underline sm:max-w-[88%]">
            {post.category.name || dict.common.uncategorized}
          </Link>
        )}
        <h3 className={`leading-snug font-bold tracking-tight group-hover:text-primary-ink ${compact ? "text-[15px]" : "text-xl sm:pr-11"}`}>
          <Link href={`/posts/${post.slug}`} className="line-clamp-2 wrap-anywhere text-inherit! after:absolute after:inset-0 after:rounded-2xl focus-visible:outline-none focus-visible:after:ring-2 focus-visible:after:ring-primary-ink">
            {post.title}
          </Link>
        </h3>
        {!compact && post.summary && <p className="mt-2 line-clamp-2 text-sm leading-relaxed wrap-anywhere text-text-secondary">{post.summary}</p>}
        <div className={`flex flex-wrap items-center gap-x-3 gap-y-1 text-text-secondary ${compact ? "mt-1.5 text-xs" : "mt-3 text-[13px]"}`}>
          {!compact && post.author.name && (
            <Link href={`/authors/${post.author.username || post.authorId}`} className="relative flex min-w-0 items-center gap-2 font-semibold text-inherit! hover:underline">
              <MediaImage width={28} height={28} src={post.author.avatar} alt="" className="size-7 rounded-full object-cover" />
              <span className="truncate">{post.author.name}</span>
            </Link>
          )}
          {!compact && post.publishedAt && <span>{post.publishedAt}</span>}
          <span className="inline-flex items-center gap-1.5"><ClockCircleOutlined aria-hidden />{post.readingTimeMinutes} {dict.common.minRead}</span>
        </div>
        {!compact && progress > 0 && (
          <div className="mt-3 flex items-center gap-3">
            <div className="h-1.5 flex-1 overflow-hidden rounded-full bg-(--surface-muted)">
              <div className="h-full rounded-full bg-primary-ink" style={{ width: `${progress}%` }} />
            </div>
            <span className="inline-flex items-center gap-1 text-xs font-medium text-primary-ink">
              {progress === 100 ? <><CheckOutlined aria-hidden />{dict.reports.finished}</> : `${dict.myPosts.progressRead} ${progress}%`}
            </span>
          </div>
        )}
      </div>
      <button type="button" aria-pressed={saved} title={label} aria-label={`${label} · ${post.title}`} disabled={disabled}
        onClick={() => onSave(post.numericId)}
        className={`grid size-11 shrink-0 cursor-pointer place-items-center rounded-full text-text-secondary transition-colors hover:text-primary-ink disabled:cursor-wait aria-pressed:text-primary-ink ${compact
          ? "relative hover:bg-(--primary-light)" : "absolute top-6 right-6 bg-(--surface-card) shadow-sm sm:top-3 sm:right-3 sm:bg-(--surface-muted) sm:shadow-none sm:aria-pressed:bg-(--primary-light)"}`}>
        {pending ? <LoadingOutlined aria-hidden /> : <BookmarkIcon filled={saved} className="size-[18px]" />}
      </button>
    </article>
  );
}

export function FollowedAuthor({ profile }: { profile: PublicUserProfileMessage }) {
  const { dict } = useLanguage();
  const author = mapPublicAuthor(profile);
  const [failed, setFailed] = useState(false);
  return (
    <Link href={`/authors/${encodeURIComponent(author.username || author.id)}`}
      className="group flex items-center gap-4 rounded-2xl border border-(--border-subtle) bg-(--surface-card)! p-5 text-inherit! shadow-2xs transition-shadow hover:shadow-md">
      <MediaImage src={failed ? AVATAR_PLACEHOLDER : author.avatar} alt="" width={64} height={64}
        className="size-14 shrink-0 rounded-full object-cover ring-4 ring-(--primary-light)" onError={() => setFailed(true)} />
      <div className="min-w-0 flex-1">
        <h3 className="truncate text-lg font-bold group-hover:text-primary-ink">{author.name}</h3>
        <p className="mt-1 truncate text-sm text-text-secondary">@{author.username}</p>
        <span className="mt-2 inline-flex items-center gap-2 text-sm font-semibold text-primary-ink group-hover:underline">
          {dict.authors.viewProfile}<ArrowRightOutlined aria-hidden className="text-xs" />
        </span>
      </div>
    </Link>
  );
}
