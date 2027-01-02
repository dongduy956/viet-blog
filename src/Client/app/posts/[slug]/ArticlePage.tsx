"use client";

import { useMemo, useState } from "react";
import Link from "next/link";
import { ArrowRightOutlined, ClockCircleOutlined, OrderedListOutlined } from "@ant-design/icons";
import { PublicHeader } from "@/components/public/PublicHeader";
import { PublicFooter } from "@/components/public/PublicFooter";
import { NewsletterWidget } from "@/components/public/NewsletterWidget";
import { MarkdownRenderer } from "@/components/public/MarkdownRenderer";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { useLanguage } from "@/contexts/LanguageContext";
import { useAuthSession } from "@/hooks/useAuthSession";
import { useMediaUrls } from "@/hooks/usePublicPostViews";
import { useReadingProgress } from "@/hooks/useReadingProgress";
import type { PostDto, PublicUserProfileMessage } from "@/libs/api";
import { articleHeadings, outlineHeadings } from "@/libs/articleHeadings";
import { mapPublicPost, type PublicPostView } from "@/libs/publicContent";
import { usePostBySlug, usePostComments, usePosts } from "@/services/postService";
import { usePublicAuthor } from "@/services/userService";
import { ArticleActions } from "./ArticleActions";
import { ArticleHero, AuthorLink, Cover } from "./ArticleHero";
import { Discussion } from "./Discussion";
import { ReadingGuide } from "./ReadingGuide";

/** What the server already knows, so that the article is in the page before any script runs. */
export interface InitialArticle {
  post: PostDto;
  author?: PublicUserProfileMessage;
  coverUrl?: string;
}

export function ArticlePage({ slug, initial }: { slug: string; initial?: InitialArticle }) {
  const { dict } = useLanguage();
  const { post, isLoading, error, mutate } = usePostBySlug(slug, initial?.post);
  const { user, isSessionLoading } = useAuthSession();
  useReadingProgress(isSessionLoading ? undefined : post?.id, user?.id);
  return (
    <div className="flex min-h-screen flex-col bg-background text-foreground">
      <PublicHeader />
      <main id="article-top" className="mx-auto w-full max-w-7xl flex-1 scroll-mt-24 px-4 pb-16 sm:px-6">
        {post ? <Article key={post.id} data={post} initial={initial} /> : isLoading ? (
          <div role="status" className="space-y-8 py-16 motion-safe:animate-pulse">
            <span className="sr-only">{dict.common.loadingData}</span>
            <div className="h-96 rounded-3xl bg-(--primary-light)" />
            {[85, 75, 90, 60].map(width => <div key={width} className="h-4 rounded-full bg-(--border-subtle)" style={{ width: width + "%" }} />)}
          </div>
        ) : (
          <div className="mx-auto max-w-xl space-y-4 py-20 text-center">
            {error ? <PublicRequestState error={error} onRetry={() => void mutate().catch(() => undefined)} /> : <>
              <h1 className="text-2xl font-bold">{dict.postDetail.notFoundTitle}</h1>
              <p className="text-text-secondary">{dict.postDetail.notFoundDesc}</p>
            </>}
            <Link href="/posts" className="inline-flex min-h-11 items-center gap-2 font-semibold text-primary-ink!">{dict.nav.articles}<ArrowRightOutlined /></Link>
          </div>
        )}
      </main>
      <PublicFooter />
    </div>
  );
}

function Article({ data, initial }: { data: PostDto; initial?: InitialArticle }) {
  const { dict } = useLanguage();
  const { user } = useAuthSession();
  const author = usePublicAuthor(data.authorId);
  const comments = usePostComments(data.id, { limit: 20 }, !!user);
  const related = usePosts({ categoryId: data.category?.id, limit: 5 });
  const others = (related.data?.posts ?? []).filter(item => item.id !== data.id).slice(0, 4);
  // Resolve the main cover and recommendations in a single media request.
  const awaitingPosts = related.isLoading && !related.data;
  const media = useMediaUrls(awaitingPosts ? [] : [data, ...others].map(item => item.coverMediaId ?? 0));
  const coverId = data.coverMediaId ?? 0;
  const covers = media.data ?? (coverId && initial?.coverUrl ? { [coverId]: initial.coverUrl } : undefined);
  const post = mapPublicPost(data, author.data ?? initial?.author, covers);
  const headings = useMemo(() => articleHeadings(post.content), [post.content]);
  const outline = useMemo(() => outlineHeadings(headings), [headings]);
  const [large, setLarge] = useState(false);
  const loginUrl = (hash = "") => "/login?returnUrl=" + encodeURIComponent(`/posts/${post.slug}${hash}`);

  return (
    <>
      <article>
        <ArticleHero post={post} loadingImage={!!coverId && !covers && (awaitingPosts || media.isLoading)} loginUrl={loginUrl()} />
        <div className="mx-auto mt-5 grid max-w-3xl grid-cols-1 gap-5 sm:mt-8 lg:mt-11 lg:max-w-none lg:grid-cols-[3.5rem_minmax(0,1fr)_29%] lg:items-start lg:gap-x-8 lg:gap-y-12 xl:gap-x-12">
          <ArticleActions postId={data.id} loginUrl={loginUrl()} large={large} onResize={() => setLarge(value => !value)} />
          <div className="min-w-0 lg:col-start-3 lg:row-start-1 lg:self-stretch">
            <ReadingGuide headings={outline} />
          </div>
          <div className="min-w-0 lg:col-start-2 lg:row-start-1">
            <div id="article-content">
              <MarkdownRenderer content={post.content} headings={headings} className={large ? "text-[19px] sm:text-[21px]" : "text-[17px] sm:text-[18px]"} />
            </div>
            {data.series?.map(item => (
              <Link key={item.id} href={`/series/${encodeURIComponent(item.slug)}`}
                className="mt-8 flex min-h-11 items-center gap-4 rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-4 text-foreground! hover:border-primary/50 sm:p-5">
                <OrderedListOutlined aria-hidden className="text-xl text-primary-ink" />
                <span className="min-w-0 flex-1">
                  <span className="block text-sm text-text-secondary">{dict.postDetail.seriesPartOf}</span>
                  <span className="block font-bold wrap-anywhere">{item.title}</span>
                </span>
                <span className="hidden shrink-0 text-sm font-semibold text-primary-ink sm:block">{dict.postDetail.allSeriesParts}</span>
                <ArrowRightOutlined aria-hidden className="text-primary-ink" />
              </Link>
            ))}
            {!!post.tags.length && (
              <div className="mt-8 flex flex-wrap gap-2">
                {post.tags.map(tag => (
                  <Link key={tag} href={`/tim-kiem?tag=${encodeURIComponent(tag.slice(1))}`}
                    className="rounded-full bg-(--primary-light)! px-4 py-2.5 text-sm font-semibold wrap-anywhere text-primary-ink! hover:underline">
                    {tag}
                  </Link>
                ))}
              </div>
            )}
            <footer className="mt-8 space-y-3 border-y border-(--border-subtle) py-6">
              <AuthorLink post={post} />
              {post.author.bio && <p className="leading-relaxed wrap-anywhere text-text-secondary">{post.author.bio}</p>}
            </footer>
          </div>
          <div className="min-w-0 lg:col-start-2 lg:row-start-2">
            <Discussion key={user?.id} postId={data.id} query={comments} user={user} loginUrl={loginUrl("#comments")} />
          </div>
          <NewsletterWidget className="lg:col-start-3 lg:row-start-2" />
        </div>
      </article>
      {!!others.length && <RelatedPosts posts={others.map(item => mapPublicPost(item, undefined, media.data))} />}
    </>
  );
}

function RelatedPosts({ posts }: { posts: PublicPostView[] }) {
  const { dict } = useLanguage();
  return (
    <section className="mt-12 border-t border-(--border-subtle) pt-8">
      <h2 className="mb-6 text-2xl font-bold tracking-tight">{dict.postDetail.relatedPosts}</h2>
      <div className="grid gap-6 sm:grid-cols-2 lg:grid-cols-4">
        {posts.map(item => (
          <Link key={item.id} href={`/posts/${item.slug}`} className="group min-w-0 text-foreground! hover:text-primary-ink!">
            <div className="relative mb-3 aspect-video overflow-hidden rounded-2xl bg-(--surface-muted)">
              <Cover post={item} sizes="(min-width: 1024px) 25vw, (min-width: 640px) 50vw, 100vw" />
            </div>
            <h3 className="line-clamp-3 text-lg leading-snug font-bold wrap-anywhere">{item.title}</h3>
            <span className="mt-2 inline-flex items-center gap-2 text-sm text-text-secondary"><ClockCircleOutlined aria-hidden />{item.readingTimeMinutes} {dict.common.minRead}</span>
          </Link>
        ))}
      </div>
    </section>
  );
}
