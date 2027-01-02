import { useState } from "react";
import { MediaImage } from "@/components/common/MediaImage";
import Link from "next/link";
import { CalendarOutlined, ClockCircleOutlined, EyeOutlined, HomeOutlined, RightOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { getFallbackCover, AVATAR_PLACEHOLDER, type PublicPostView } from "@/libs/publicContent";
import { FollowButton } from "./ArticleActions";

export function Cover({ post, sizes, priority = false }: { post: PublicPostView; sizes: string; priority?: boolean }) {
  const [failed, setFailed] = useState("");
  return (
    <MediaImage fill alt="" sizes={sizes} src={failed === post.coverImage ? getFallbackCover(post.numericId) : post.coverImage}
      loading={priority ? "eager" : "lazy"} fetchPriority={priority ? "high" : "auto"}
      onError={() => setFailed(post.coverImage)} className="object-cover motion-safe:transition-transform motion-safe:duration-500 group-hover:scale-105" />
  );
}

export function AuthorLink({ post, compact = false }: { post: PublicPostView; compact?: boolean }) {
  const { dict } = useLanguage();
  const { author } = post;
  const [failed, setFailed] = useState("");
  return (
    <Link href={`/authors/${author.username || post.authorId}`}
      className="flex min-w-0 flex-1 items-center gap-3 text-foreground! hover:text-primary-ink!">
      <MediaImage src={failed === author.avatar ? AVATAR_PLACEHOLDER : author.avatar} alt=""
        width={64} height={64} onError={() => setFailed(author.avatar)}
        className={`shrink-0 rounded-full object-cover ring-2 ring-white/80 ${compact ? "size-11" : "size-14"}`} />
      <span className="min-w-0">
        <span className="mb-0.5 block text-[13px] text-text-secondary">{dict.postDetail.authorRole}</span>
        <span className={`block leading-snug font-bold text-balance wrap-anywhere ${compact ? "text-sm sm:text-[15px]" : "text-lg"}`}>{author.name || dict.common.member}</span>
      </span>
    </Link>
  );
}

export function ArticleHero({ post, loadingImage, loginUrl }: {
  post: PublicPostView;
  loadingImage: boolean;
  loginUrl: string;
}) {
  const { dict, locale } = useLanguage();
  const { category } = post;
  const categoryPath = category.slug ? `/categories/${category.slug}` : "/categories";
  return (
    <>
      <nav aria-label={dict.nav.articles} className="flex items-center gap-2 py-2 text-[13px] font-medium text-text-secondary sm:gap-3 sm:py-3 sm:text-sm">
        <Link href="/" aria-label={dict.nav.home} className="inline-flex min-h-11 shrink-0 items-center gap-2 text-text-secondary! hover:text-primary-ink!">
          <HomeOutlined aria-hidden /><span className="hidden sm:inline">{dict.nav.home}</span>
        </Link>
        <RightOutlined aria-hidden className="text-[10px] opacity-60" />
        <Link href="/posts" className="inline-flex min-h-11 shrink-0 items-center text-text-secondary! hover:text-primary-ink!">{dict.nav.articles}</Link>
        {category.slug && <>
          <RightOutlined aria-hidden className="text-[10px] opacity-60" />
          <Link href={categoryPath} className="min-w-0 truncate py-3 text-primary-ink! hover:underline">{category.name}</Link>
        </>}
      </nav>
      <div className="grid overflow-hidden rounded-3xl border border-primary/10 bg-(--primary-light) lg:grid-cols-[1.1fr_1fr] dark:bg-[#142b2b]">
        <div className="flex min-w-0 flex-col justify-center p-5 sm:p-8 xl:px-11 xl:py-10">
          <div className="flex flex-wrap items-center gap-x-4 gap-y-2 text-[13px] font-medium text-text-secondary sm:text-sm">
            <Link href={categoryPath} className="inline-flex items-center gap-2 rounded-full bg-(--surface-card)! px-3.5 py-2 font-semibold wrap-anywhere text-primary-ink! hover:underline">
              <span aria-hidden className="size-2 shrink-0 rounded-full bg-primary-ink" />{category.name || dict.common.uncategorized}
            </Link>
            {post.publishedAt && <span className="inline-flex items-center gap-2"><CalendarOutlined aria-hidden />{post.publishedAt}</span>}
          </div>
          <h1 className="mt-4 text-[28px] leading-[1.16] font-bold tracking-tight text-balance wrap-anywhere text-[#153f38] sm:text-4xl xl:text-[42px] dark:text-white">{post.title}</h1>
          {post.summary && <p className="mt-4 text-[15px] leading-relaxed wrap-anywhere text-text-secondary sm:text-[17px] dark:text-slate-300">{post.summary}</p>}
          <div className="mt-4 flex flex-wrap items-center gap-x-5 gap-y-1 text-[13px] font-medium text-text-secondary sm:text-sm">
            <span className="inline-flex items-center gap-2"><ClockCircleOutlined aria-hidden />{post.readingTimeMinutes} {dict.common.minRead}</span>
            <span className="inline-flex items-center gap-2"><EyeOutlined aria-hidden />{post.viewCount.toLocaleString(locale)} {dict.common.views}</span>
          </div>
          <div className="mt-5 flex flex-wrap items-center justify-between gap-3 border-t border-primary/15 pt-5 dark:border-white/15">
            <div className="min-w-[min(100%,10rem)] flex-1"><AuthorLink post={post} compact /></div>
            <FollowButton authorId={post.authorId} loginUrl={loginUrl} />
          </div>
        </div>
        <div className="relative aspect-[1.85] bg-primary/10 lg:aspect-auto">
          {loadingImage ? <div className="absolute inset-0 bg-primary/10 motion-safe:animate-pulse" /> : <Cover post={post} sizes="(min-width: 1024px) 50vw, 100vw" priority />}
        </div>
      </div>
    </>
  );
}
