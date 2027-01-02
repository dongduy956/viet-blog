import Link from "next/link";
import { useRouter } from "next/navigation";
import { App } from "antd";
import {
  CalendarOutlined, ClockCircleOutlined, CloseOutlined, EyeOutlined, ReadOutlined, StarFilled,
} from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { useAuthSession } from "@/hooks/useAuthSession";
import { useMediaUrls } from "@/hooks/usePublicPostViews";
import { mapPublicPost } from "@/libs/publicContent";
import { Cover, SaveButton } from "@/components/public/HomeStories";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { InfiniteScrollTrigger } from "@/components/public/InfiniteScrollTrigger";
import { useInfinitePosts, useSavedPostIds, useSavePost, useUnsavePost } from "@/services/postService";

export function AuthorArticles({ authorId, sort, tag, tagName, clearHref }: {
  authorId: number;
  sort: "popular" | "newest";
  tag: string;
  tagName?: string;
  clearHref: string;
}) {
  const { dict, locale } = useLanguage();
  const { message } = App.useApp();
  const router = useRouter();
  const { isAuthenticated } = useAuthSession();
  const saved = useSavedPostIds(isAuthenticated);
  const savedIds = new Set(isAuthenticated ? saved.data?.postIds : []);
  const save = useSavePost();
  const unsave = useUnsavePost();
  const feed = useInfinitePosts({ authorId, limit: 8, sortBy: sort, tagSlugs: tag ? [tag] : undefined });
  const posts = feed.data?.posts ?? [];
  const media = useMediaUrls(posts.map(post => post.coverMediaId ?? 0));

  async function toggleSave(id: number) {
    if (!isAuthenticated) {
      router.push("/login?returnUrl=" + encodeURIComponent(window.location.pathname + window.location.search));
      return;
    }
    try {
      await (savedIds.has(id) ? unsave : save).trigger(id);
      await saved.mutate();
    } catch {
      message.error(dict.common.savePostError);
    }
  }

  return (
    <section aria-label={dict.authors.tabPosts} className="space-y-5">
      {tag && (
        <Link href={clearHref} scroll={false} aria-label={dict.authors.clearTopic + " · " + (tagName || tag)}
          className="inline-flex min-h-11 max-w-full items-center gap-2 rounded-full bg-(--primary-light)! px-4 text-sm font-semibold wrap-anywhere text-primary-ink! hover:underline">
          #{tagName || tag}<CloseOutlined aria-hidden className="text-xs" />
        </Link>
      )}
      {feed.isLoading && (
        <div role="status" className="space-y-5 motion-safe:animate-pulse">
          <span className="sr-only">{dict.common.loadingData}</span>
          {[1, 2, 3].map(n => <div key={n} className="h-52 rounded-2xl bg-(--surface-muted)" />)}
        </div>
      )}
      <PublicRequestState error={!feed.data && feed.error} onRetry={() => void feed.mutate().catch(() => undefined)} />
      {feed.data && !posts.length && (
        <div role="status" className="rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-10 text-center">
          <ReadOutlined aria-hidden className="text-3xl text-primary-ink" />
          <p className="mt-3 font-semibold">{tag ? dict.search.noResults : dict.authors.noPosts}</p>
        </div>
      )}
      {posts.map((item, index) => {
        const post = mapPublicPost(item, undefined, media.data);
        return (
          <article key={post.id} className="group relative flex min-w-0 flex-col rounded-2xl border border-(--border-subtle) bg-(--surface-card) shadow-2xs transition-[border-color,box-shadow] hover:border-primary/30 hover:shadow-md sm:flex-row">
            <div className="relative aspect-[2] overflow-hidden rounded-t-2xl bg-(--surface-muted) sm:aspect-auto sm:w-[34%] sm:shrink-0 sm:rounded-l-2xl sm:rounded-tr-none">
              {item.coverMediaId && media.isLoading && !media.data?.[item.coverMediaId]
                ? <div className="absolute inset-0 bg-(--primary-light) motion-safe:animate-pulse" />
                : <Cover post={post} sizes="(min-width: 640px) 34vw, 100vw" priority={index === 0} />}
              {post.isFeatured && <span className="absolute bottom-3 left-3 inline-flex items-center gap-2 rounded-full bg-[#123a32]/90 px-3 py-1.5 text-xs font-semibold text-white">
                <StarFilled aria-hidden className="text-amber-300!" />{dict.postDetail.featuredBadge}
              </span>}
            </div>
            <div className="min-w-0 flex-1 p-5 sm:pr-6 xl:p-6">
              <div className="mb-2 flex min-w-0 flex-wrap items-center gap-x-3 gap-y-1 pr-9 text-[13px] font-medium text-text-secondary">
                <Link href={post.category.slug ? `/categories/${post.category.slug}` : "/categories"}
                  className="relative z-10 truncate font-semibold text-primary-ink! hover:underline">{post.category.name || dict.common.uncategorized}</Link>
                {post.publishedAt && <span className="inline-flex items-center gap-1.5"><CalendarOutlined aria-hidden />{post.publishedAt}</span>}
              </div>
              <h2 className="text-xl leading-snug font-bold tracking-tight group-hover:text-primary-ink xl:text-[22px]">
                <Link href={`/posts/${post.slug}`} className="line-clamp-3 wrap-anywhere text-inherit! after:absolute after:inset-0 after:rounded-2xl focus-visible:outline-none focus-visible:after:ring-2 focus-visible:after:ring-primary-ink">
                  {post.title}
                </Link>
              </h2>
              {post.summary && <p className="mt-2 line-clamp-2 text-[15px] leading-relaxed wrap-anywhere text-text-secondary">{post.summary}</p>}
              <div className="mt-4 flex flex-wrap gap-x-5 gap-y-1 text-[13px] text-text-secondary">
                <span className="inline-flex items-center gap-1.5"><ClockCircleOutlined aria-hidden />{post.readingTimeMinutes} {dict.common.minRead}</span>
                <span className="inline-flex items-center gap-1.5"><EyeOutlined aria-hidden />{post.viewCount.toLocaleString(locale)} {dict.common.views}</span>
              </div>
            </div>
            <div className="absolute top-2 right-2">
              <SaveButton post={post} saved={savedIds.has(item.id)} onSave={toggleSave} />
            </div>
          </article>
        );
      })}
      {feed.data && <InfiniteScrollTrigger hasMore={feed.hasMore} loading={feed.isLoadingMore} onLoadMore={feed.loadMore} error={feed.error} />}
    </section>
  );
}
