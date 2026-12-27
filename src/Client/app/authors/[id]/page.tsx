"use client";

import { Suspense, use } from "react";
import Link from "next/link";
import { usePathname, useSearchParams } from "next/navigation";
import { ArrowRightOutlined, CalendarOutlined, ExportOutlined, TagsOutlined } from "@ant-design/icons";
import { FilterSelect } from "@/components/public/FilterSelect";
import { PublicHeader } from "@/components/public/PublicHeader";
import { PublicFooter } from "@/components/public/PublicFooter";
import { NewsletterWidget } from "@/components/public/NewsletterWidget";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { usePublicAuthor, usePublicAuthorProfiles } from "@/services/userService";
import { usePublicContentOverview } from "@/services/publicContentService";
import { useLanguage } from "@/contexts/LanguageContext";
import { AuthorProfile, FollowButton, Portrait } from "./AuthorProfile";
import { AuthorArticles } from "./AuthorArticles";

const panel = "min-w-0 rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-5 shadow-2xs xl:p-6";
const title = "text-lg leading-snug font-bold tracking-tight xl:text-xl";
const chip = "inline-flex min-h-11 max-w-full items-center gap-2 rounded-full bg-(--primary-light)! px-4 py-2 text-sm font-semibold wrap-anywhere text-primary-ink! hover:underline";

function RelatedAuthors({ authorId, category }: { authorId: number; category: string }) {
  const { dict } = useLanguage();
  const result = usePublicContentOverview({ categorySlug: category });
  const ids = (result.data?.authors ?? []).filter(item => item.authorId !== authorId && item.postCount > 0)
    .slice(0, 4).map(item => item.authorId);
  const profiles = usePublicAuthorProfiles(ids);
  const related = profiles.data?.filter(item => ids.includes(item.id));
  if (!related?.length) return null;

  return (
    <section className={panel}>
      <h2 className={title}>{dict.authors.sameCategory}</h2>
      <ul className="mt-2 divide-y divide-(--border-subtle)">
        {related.map(item => (
          <li key={item.id} className="flex items-center gap-3 py-4">
            <Link href={`/authors/${encodeURIComponent(item.username || item.id)}`}
              className="flex min-w-0 flex-1 items-center gap-3 text-foreground! hover:text-primary-ink!">
              <Portrait src={item.avatarUrl} />
              <div className="min-w-0">
                <span className="block truncate text-[15px] font-semibold">{item.displayName || item.username}</span>
                {item.username && <span className="block truncate text-[13px] text-text-secondary">@{item.username}</span>}
              </div>
            </Link>
            <FollowButton author={item} compact />
          </li>
        ))}
      </ul>
      <Link href={`/authors?category=${encodeURIComponent(category)}`}
        className="inline-flex min-h-11 items-center gap-2 text-sm font-semibold text-primary-ink! hover:underline">
        {dict.common.viewAll}<ArrowRightOutlined aria-hidden />
      </Link>
    </section>
  );
}

function ProfileContent({ id }: { id: string }) {
  const { dict, locale } = useLanguage();
  const labels = dict.authors;
  const path = usePathname();
  const params = useSearchParams();
  const section = params.get("tab");
  const tab = section === "about" || section === "topics" ? section : "posts";
  const tag = params.get("tag") ?? "";
  const sort = params.get("sort") === "popular" ? "popular" : "newest";
  const profile = usePublicAuthor(id);
  const author = profile.data;
  const overview = usePublicContentOverview({ authorId: author?.id }, !!author?.id);

  if (!author) return (
    <div className="space-y-5 py-10 text-center">
      {profile.isLoading ? (
        <div role="status" className="h-64 rounded-3xl bg-(--primary-light) motion-safe:animate-pulse">
          <span className="sr-only">{dict.common.loadingData}</span>
        </div>
      ) : <>
        <PublicRequestState error={profile.error} empty onRetry={() => void profile.mutate().catch(() => undefined)} />
        <Link className="inline-flex min-h-11 items-center gap-2 font-semibold text-primary-ink! hover:underline" href="/authors">
          {labels.all}<ArrowRightOutlined aria-hidden />
        </Link>
      </>}
    </div>
  );

  const tags = (overview.data?.tags ?? []).filter(topic => topic.postCount > 0);
  const categories = (overview.data?.categories ?? []).filter(item => item.postCount > 0)
    .sort((a, b) => b.postCount - a.postCount);
  const joined = author.createdAt ? new Date(author.createdAt) : null;

  function href(target: string, topic = "", order: string = sort) {
    const query = new URLSearchParams();
    if (target !== "posts") query.set("tab", target);
    if (topic) query.set("tag", topic);
    if (order === "popular") query.set("sort", order);
    return query.size ? path + "?" + query : path;
  }

  return (
    <>
      <AuthorProfile author={author} overview={overview.data} refresh={() => void profile.mutate().catch(() => undefined)} />
      <PublicRequestState error={!overview.data && overview.error} onRetry={() => void overview.mutate().catch(() => undefined)} />
      <div className="mt-6 grid grid-cols-1 items-start gap-6 lg:mt-8 lg:grid-cols-[minmax(0,1fr)_31%] xl:gap-8">
        <div className="min-w-0 space-y-5">
          <div className="flex flex-wrap items-center justify-between gap-x-3 gap-y-4 border-b border-(--border-subtle) max-sm:pb-3">
            <nav aria-label={labels.profileSections} className="flex gap-5 max-sm:w-full max-sm:justify-between max-sm:gap-1 sm:gap-7">
              {[
                { key: "posts", label: labels.tabPosts },
                { key: "topics", label: labels.tabTopics },
                { key: "about", label: labels.tabAbout },
              ].map(item => (
                <Link key={item.key} href={href(item.key)} scroll={false} aria-current={item.key === tab ? "page" : undefined}
                  className="inline-flex min-h-14 items-center gap-2 border-b-[3px] border-transparent text-sm font-semibold text-text-secondary! hover:text-primary-ink! aria-[current]:border-primary-ink aria-[current]:text-primary-ink! sm:min-h-16 sm:text-base">
                  {item.label}
                  {item.key === "posts" && overview.data && <span className="rounded-full bg-(--primary-light) px-2.5 py-0.5 text-[13px] text-primary-ink">{overview.data.totalPosts ?? 0}</span>}
                </Link>
              ))}
            </nav>
            {tab === "posts" && (
              <FilterSelect label={dict.search.sortFilter} value={sort} className="mb-1 max-sm:w-full sm:w-44"
                onChange={value => window.history.replaceState(null, "", href("posts", tag, value))}
                options={[
                  { value: "newest", label: dict.categories.sortNewest },
                  { value: "popular", label: dict.categories.sortMostRead },
                ]} />
            )}
          </div>

          {tab === "posts" && <AuthorArticles authorId={author.id} sort={sort} tag={tag}
            tagName={tags.find(item => item.slug === tag)?.name} clearHref={href("posts")} />}
          {tab === "topics" && (
            <section className={panel}>
              <h2 className={title}>{labels.featuredTopics}</h2>
              <PublicRequestState loading={overview.isLoading} />
              {overview.data && !tags.length && <p className="mt-4 text-text-secondary">{labels.noTopics}</p>}
              <ul className="mt-3 divide-y divide-(--border-subtle)">
                {tags.map(item => (
                  <li key={item.id} className="flex items-center gap-3 py-2">
                    <Link href={href("posts", item.slug)} scroll={false} className="flex min-h-11 min-w-0 flex-1 flex-wrap items-center justify-between gap-2 font-semibold wrap-anywhere text-primary-ink! hover:underline">
                      #{item.name}<span className="text-sm font-medium text-text-secondary">{item.postCount.toLocaleString(locale)} {dict.common.posts}</span>
                    </Link>
                    <Link href={`/tim-kiem?tag=${encodeURIComponent(item.slug)}`} aria-label={labels.exploreTopic + " · " + item.name} title={labels.exploreTopic}
                      className="grid size-11 shrink-0 place-items-center rounded-full text-text-secondary! hover:bg-(--primary-light)! hover:text-primary-ink!"><ExportOutlined aria-hidden /></Link>
                  </li>
                ))}
              </ul>
            </section>
          )}
          {tab === "about" && (
            <section className={panel + " space-y-4"}>
              <h2 className={title + " wrap-anywhere"}>{labels.aboutAuthor} {author.displayName || author.username}</h2>
              <p className="leading-relaxed whitespace-pre-line wrap-anywhere text-text-secondary">{author.bio || labels.noBio}</p>
              {joined && Number.isFinite(joined.getTime()) && <p className="flex items-center gap-2 text-sm text-text-secondary">
                <CalendarOutlined aria-hidden />{labels.joined} {joined.toLocaleDateString(locale, { month: "long", year: "numeric" })}
              </p>}
              {!!categories.length && (
                <div className="space-y-3 border-t border-(--border-subtle) pt-5">
                  <h3 className="font-semibold">{dict.nav.categories}</h3>
                  <div className="flex flex-wrap gap-2">
                    {categories.map(item => <Link className={chip} key={item.id} href={`/categories/${item.slug}`}>{item.name}</Link>)}
                  </div>
                </div>
              )}
            </section>
          )}
        </div>

        <aside className="min-w-0 space-y-6">
          {tab !== "topics" && !!tags.length && (
            <section className={panel}>
              <h2 className={title + " flex items-center gap-2.5"}><TagsOutlined aria-hidden className="text-primary-ink" />{labels.featuredTopics}</h2>
              <div className="mt-4 flex flex-wrap gap-2">
                {tags.slice(0, 5).map(item => (
                  <Link key={item.id} href={href("posts", item.slug)} aria-current={tag === item.slug ? "page" : undefined}
                    className={chip + " aria-[current]:bg-primary! aria-[current]:text-white!"}>#{item.name}</Link>
                ))}
              </div>
              {tags.length > 5 && <Link className="mt-2 inline-flex min-h-11 items-center gap-2 text-sm font-semibold text-primary-ink! hover:underline" href={href("topics")}>{dict.common.viewAll}<ArrowRightOutlined aria-hidden /></Link>}
            </section>
          )}
          {categories[0]?.slug && <RelatedAuthors authorId={author.id} category={categories[0].slug} />}
          <NewsletterWidget />
        </aside>
      </div>
    </>
  );
}

export default function AuthorDetailPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = use(params);
  return (
    <div className="flex min-h-screen flex-col bg-background text-foreground">
      <PublicHeader />
      <main className="mx-auto w-full min-w-0 max-w-7xl flex-1 px-4 pb-16 sm:px-6">
        <Suspense><ProfileContent key={id} id={id} /></Suspense>
      </main>
      <PublicFooter />
    </div>
  );
}
