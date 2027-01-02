import type { MetadataRoute } from "next";
import { connection } from "next/server";
import { getSiteUrl, loadSitemapContent } from "@/services/publicContent.server";

export default async function sitemap(): Promise<MetadataRoute.Sitemap> {
    // The content is not there while the image is built.
    await connection();
    const site = getSiteUrl();
    const { posts, categories, series } = await loadSitemapContent();
    const authors = new Set(posts.map(post => post.authorId).filter(Boolean));
    return [
        ...["", "/posts", "/categories", "/series", "/authors", "/faq", "/lien-he", "/privacy", "/terms"]
            .map(path => ({ url: site + path })),
        ...posts.map(post => ({
            url: `${site}/posts/${encodeURIComponent(post.slug)}`,
            lastModified: post.updatedAt || post.publishedAt || undefined,
        })),
        ...categories.map(item => ({ url: `${site}/categories/${encodeURIComponent(item.slug)}` })),
        ...series.map(item => ({ url: `${site}/series/${encodeURIComponent(item.slug)}` })),
        ...[...authors].map(id => ({ url: `${site}/authors/${id}` })),
    ];
}
