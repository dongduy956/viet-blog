import type { Metadata } from "next";
import { notFound, permanentRedirect } from "next/navigation";
import { jsonForScript, pageMetadata, plainExcerpt } from "@/libs/seo";
import { getSiteUrl, loadAuthor, loadMediaUrl, loadPost } from "@/services/publicContent.server";
import { loadPublicSiteSettings } from "@/services/siteSettings.server";
import type { PostDto } from "@/libs/api";
import { ArticlePage } from "./ArticlePage";

type Props = { params: Promise<{ slug: string }> };

const postPath = (post: PostDto) => `/posts/${encodeURIComponent(post.slug)}`;
const describe = (post: PostDto) => post.seoDescription || post.summary || plainExcerpt(post.content ?? "");

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const result = await loadPost(decodeURIComponent((await params).slug));
  if (result.state !== "ok") return {};
  const post = result.value;
  const [{ siteName, shareImageUrl }, image] = await Promise.all([loadPublicSiteSettings(), loadMediaUrl(post.coverMediaId)]);
  return pageMetadata({
    title: post.seoTitle || `${post.title} | ${siteName}`,
    description: describe(post),
    path: postPath(post),
    siteName,
    image: image || shareImageUrl,
    article: {
      publishedTime: post.publishedAt || undefined,
      modifiedTime: post.updatedAt,
      author: `${getSiteUrl()}/authors/${post.authorId}`,
      section: post.category?.name,
      tags: post.tags?.map(tag => tag.name),
    },
  });
}

export default async function Page({ params }: Props) {
  const slug = decodeURIComponent((await params).slug);
  const result = await loadPost(slug);
  if (result.state === "missing") notFound();
  if (result.state === "unavailable") return <ArticlePage slug={slug} />;

  const post = result.value;
  // An old address of the post still finds it.
  if (post.slug && post.slug !== slug) permanentRedirect(postPath(post));

  const [{ siteName }, author, coverUrl] = await Promise.all([
    loadPublicSiteSettings(), loadAuthor(post.authorId), loadMediaUrl(post.coverMediaId),
  ]);
  const writer = author.state === "ok" ? author.value : undefined;
  const site = getSiteUrl();
  const article = {
    "@context": "https://schema.org",
    "@type": "BlogPosting",
    headline: post.title,
    description: describe(post),
    datePublished: post.publishedAt || undefined,
    dateModified: post.updatedAt,
    mainEntityOfPage: site + postPath(post),
    image: coverUrl ? [new URL(coverUrl, site).href] : undefined,
    author: {
      "@type": "Person",
      name: writer?.displayName || writer?.username || post.authorName,
      url: `${site}/authors/${post.authorId}`,
    },
    publisher: { "@type": "Organization", name: siteName, url: site },
    articleSection: post.category?.name,
    keywords: post.tags?.map(tag => tag.name).join(", ") || undefined,
  };
  return (
    <>
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonForScript(article) }} />
      <ArticlePage slug={slug} initial={{ post, author: writer, coverUrl }} />
    </>
  );
}
