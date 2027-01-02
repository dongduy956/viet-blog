import { useState } from "react";
import { MediaImage } from "@/components/common/MediaImage";
import Link from "next/link";
import {
  ArrowRightOutlined, ClockCircleOutlined, EyeOutlined, FireFilled,
  LeftOutlined, LoadingOutlined, RightOutlined, StarFilled,
} from "@ant-design/icons";
import { BookmarkIcon } from "@/components/common/BookmarkIcon";
import { useLanguage } from "@/contexts/LanguageContext";
import { getFallbackCover, type PublicPostView } from "@/libs/publicContent";

interface StoryProps {
  post: PublicPostView;
  saved: boolean;
  onSave: (id: number) => Promise<void>;
}

export function Cover({ post, sizes, priority = false }: { post: PublicPostView; sizes: string; priority?: boolean }) {
  const [failed, setFailed] = useState("");
  const src = post.coverImage;
  return (
    <MediaImage fill sizes={sizes} priority={priority} alt=""
      src={src === failed || src === getFallbackCover(post.numericId) ? "/images/search-book.svg" : src}
      onError={() => setFailed(src)}
      className="object-cover motion-safe:transition-transform motion-safe:duration-500 motion-safe:group-hover:scale-[1.035]" />
  );
}

export function SaveButton({ post, saved, onSave }: StoryProps) {
  const { dict } = useLanguage();
  const [pending, setPending] = useState(false);
  const label = saved ? dict.common.unsavePost : dict.common.savePost;
  return (
    <button type="button" disabled={pending} aria-label={`${label} · ${post.title}`} title={label} aria-pressed={saved}
      onClick={async () => {
        setPending(true);
        try { await onSave(post.numericId); } finally { setPending(false); }
      }}
      className="relative grid size-11 shrink-0 cursor-pointer place-items-center rounded-full text-slate-700 transition-colors before:absolute before:inset-0.5 before:rounded-full before:bg-white/95 before:shadow-sm hover:text-primary hover:before:bg-white disabled:cursor-wait aria-pressed:text-primary">
      {pending ? <LoadingOutlined className="relative" /> : <BookmarkIcon className="relative size-[18px]" filled={saved} />}
    </button>
  );
}

function Byline({ post }: { post: PublicPostView }) {
  const { dict } = useLanguage();
  return (
    <div className="flex min-w-0 flex-wrap items-center gap-x-3 gap-y-2 text-[13px]">
      {post.author.name && (
        <Link href={`/authors/${post.author.username || post.authorId}`} className="relative flex min-w-0 items-center gap-2.5 text-inherit! hover:underline">
          <MediaImage src={post.author.avatar} alt="" width={32} height={32} className="size-8 shrink-0 rounded-full border border-white/40 object-cover" />
          <span className="truncate font-semibold">{post.author.name}</span>
        </Link>
      )}
      {post.publishedAt && <span className="hidden items-center gap-3 sm:flex">{post.author.name && <span aria-hidden>·</span>}{post.publishedAt}</span>}
      <span className="inline-flex items-center gap-1.5 whitespace-nowrap"><ClockCircleOutlined aria-hidden />{post.readingTimeMinutes} {dict.common.minRead}</span>
    </div>
  );
}

export function Spotlight({ stories, savedIds, onSave }: {
  stories: PublicPostView[];
  savedIds: Set<number>;
  onSave: StoryProps["onSave"];
}) {
  const { dict } = useLanguage();
  const [index, setIndex] = useState(0);
  const current = index % stories.length;
  const post = stories[current];
  if (!post) return null;
  const control = "grid size-11 cursor-pointer place-items-center rounded-full border border-white/55 bg-black/15 text-sm text-white backdrop-blur-sm transition-colors hover:bg-white hover:text-primary";
  return (
    <article aria-label={post.isFeatured ? dict.home.featuredSection : dict.home.latestSection} className="relative isolate flex min-h-[360px] flex-col justify-between overflow-hidden rounded-3xl bg-[#173e39] text-white sm:min-h-[430px] lg:min-h-[456px]">
      <div className="absolute inset-0 -z-10">
        <Cover post={post} sizes="(min-width: 1024px) 60vw, 100vw" priority />
        <div className="absolute inset-0 bg-linear-to-t from-[#051b1b]/95 via-[#0a2222]/60 to-black/5" />
      </div>
      <div className="pointer-events-none relative z-10 flex items-center justify-between p-4 sm:p-6 [&_button]:pointer-events-auto">
        <span className="inline-flex min-h-9 items-center gap-2 rounded-full bg-[#102c2a]/75 px-4 text-[13px] font-semibold text-white backdrop-blur-md">
          <StarFilled aria-hidden className="text-amber-300!" />{post.isFeatured ? dict.postDetail.featuredBadge : dict.home.latestSection}
        </span>
        <SaveButton key={post.id} post={post} saved={savedIds.has(post.numericId)} onSave={onSave} />
      </div>
      <div className="p-5 pt-8 sm:p-8 lg:p-9">
        <div aria-live="polite" aria-atomic="true">
          {post.category.name && (
            <Link href={`/categories/${post.category.slug}`} className="relative z-10 mb-3 inline-flex max-w-full items-center gap-2.5 text-xs font-bold tracking-[0.13em] text-emerald-100! uppercase hover:underline">
              <span className="h-0.5 w-7 shrink-0 bg-emerald-200" /><span className="truncate">{post.category.name}</span>
            </Link>
          )}
          <h1 className="text-[26px] leading-[1.19] font-bold tracking-[-0.025em] text-balance sm:text-[36px] lg:text-[34px] xl:text-[40px]">
            <Link href={`/posts/${post.slug}`} className="line-clamp-3 wrap-anywhere text-white! after:absolute after:inset-0 focus-visible:outline-none focus-visible:after:ring-4 focus-visible:after:ring-emerald-300 focus-visible:after:ring-inset">
              {post.title}
            </Link>
          </h1>
          {post.summary && <p className="mt-3 hidden max-w-xl text-[15px] leading-relaxed text-white/90 sm:line-clamp-2">{post.summary}</p>}
        </div>
        <div className="mt-5 flex flex-wrap items-center justify-between gap-3 sm:mt-6">
          <Byline post={post} />
          {stories.length > 1 && (
            <div className="relative flex items-center gap-2 max-sm:w-full">
              <span className="mr-auto text-sm font-semibold tabular-nums sm:mr-2">{current + 1} <span className="font-normal text-white/80">/ {stories.length}</span></span>
              <button type="button" aria-label={dict.postDetail.prevArticle} onClick={() => setIndex((current + stories.length - 1) % stories.length)} className={control}><LeftOutlined aria-hidden /></button>
              <button type="button" aria-label={dict.postDetail.nextArticle} onClick={() => setIndex((current + 1) % stories.length)} className={control}><RightOutlined aria-hidden /></button>
            </div>
          )}
        </div>
      </div>
    </article>
  );
}

export function ViewAll({ href }: { href: string }) {
  const { dict } = useLanguage();
  return (
    <Link href={href} className="inline-flex min-h-11 shrink-0 items-center gap-2 text-sm font-semibold text-primary-ink! hover:underline">
      {dict.common.viewAll}<ArrowRightOutlined aria-hidden className="text-xs" />
    </Link>
  );
}

export function MostRead({ posts }: { posts: PublicPostView[] }) {
  const { dict, locale } = useLanguage();
  return (
    <section className="flex min-w-0 flex-col gap-3">
      <div className="flex items-center justify-between gap-2">
        <h2 className="flex items-center gap-2.5 text-[23px] font-bold tracking-tight"><FireFilled aria-hidden className="text-[22px] text-orange-500!" />{dict.home.mostRead}</h2>
        <ViewAll href="/tim-kiem?sort=popular" />
      </div>
      <div className="grid flex-1 divide-y divide-(--border-subtle)">
        {posts.map(post => (
          <article key={post.id} className="group relative flex items-center gap-4 py-4 first:pt-0 last:pb-0">
            <div className="relative aspect-[1.25] w-[31%] max-w-36 shrink-0 overflow-hidden rounded-2xl bg-(--primary-light)">
              <Cover post={post} sizes="144px" />
            </div>
            <div className="min-w-0 flex-1">
              <div className="mb-1 truncate text-xs font-semibold text-primary-ink">{post.category.name || dict.common.uncategorized}</div>
              <h3 className="text-base leading-snug font-bold tracking-[-0.01em] transition-colors group-hover:text-primary-ink xl:text-[17px]">
                <Link href={`/posts/${post.slug}`} className="line-clamp-2 wrap-anywhere text-inherit! after:absolute after:inset-0">{post.title}</Link>
              </h3>
              <div className="mt-2 flex flex-wrap items-center gap-x-3 text-xs text-text-secondary">
                <span className="inline-flex items-center gap-1.5"><ClockCircleOutlined aria-hidden />{post.readingTimeMinutes} {dict.common.minRead}</span>
                <span className="inline-flex items-center gap-1.5"><EyeOutlined aria-hidden className="text-sm" />{post.views.toLocaleString(locale)}<span className="sr-only">{dict.common.views}</span></span>
              </div>
            </div>
          </article>
        ))}
      </div>
    </section>
  );
}

export function ArticleCard({ post, saved, onSave, list = false }: StoryProps & { list?: boolean }) {
  const { dict } = useLanguage();
  return (
    <article className={`group relative flex min-w-0 rounded-2xl border border-(--border-subtle) bg-(--surface-card) shadow-2xs transition-shadow hover:shadow-md ${list ? "flex-row" : "flex-col"}`}>
      <div className={`relative overflow-hidden bg-(--primary-light) ${list ? "w-1/3 shrink-0 rounded-l-2xl" : "aspect-[1.9] rounded-t-2xl"}`}>
        <Cover post={post} sizes="(min-width: 1024px) 33vw, (min-width: 640px) 50vw, 100vw" />
      </div>
      <div className={`flex min-w-0 flex-1 flex-col ${list ? "p-3 sm:p-5" : "p-5"}`}>
        <Link href={post.category.slug ? `/categories/${post.category.slug}` : "/categories"}
          className="relative z-10 mb-2 max-w-full self-start truncate text-[13px] font-semibold text-primary-ink! hover:underline">
          {post.category.name || dict.common.uncategorized}
        </Link>
        <h3 className={`mb-2 leading-snug font-bold tracking-tight transition-colors group-hover:text-primary-ink ${list ? "text-base sm:text-xl" : "text-xl"}`}>
          <Link href={`/posts/${post.slug}`} className={`wrap-anywhere text-inherit! after:absolute after:inset-0 after:rounded-2xl focus-visible:outline-none focus-visible:after:ring-2 focus-visible:after:ring-primary-ink ${list ? "line-clamp-3 sm:line-clamp-2" : "line-clamp-2"}`}>
            {post.title}
          </Link>
        </h3>
        {post.summary && <p className={`mb-4 text-sm leading-relaxed wrap-anywhere text-text-secondary ${list ? "hidden sm:line-clamp-2" : "line-clamp-2"}`}>{post.summary}</p>}
        <div className={`mt-auto border-t border-(--border-subtle) text-text-secondary ${list ? "pt-2 sm:pt-4" : "pt-4"}`}><Byline post={post} /></div>
      </div>
      <div className={`absolute ${list ? "top-1 left-1 sm:top-3 sm:left-3" : "top-3 right-3"}`}><SaveButton post={post} saved={saved} onSave={onSave} /></div>
    </article>
  );
}
