import { connection } from "next/server";
import { escapeXml, plainExcerpt } from "@/libs/seo";
import { getSiteUrl, loadLatestPosts } from "@/services/publicContent.server";
import { loadPublicSiteSettings } from "@/services/siteSettings.server";

export async function GET() {
    await connection();
    const site = getSiteUrl();
    const [{ siteName, description }, posts] = await Promise.all([loadPublicSiteSettings(), loadLatestPosts(30)]);
    const items = posts.map(post => {
        const url = `${site}/posts/${encodeURIComponent(post.slug)}`;
        const date = new Date(post.publishedAt || post.createdAt);
        return [
            "<item>",
            `<title>${escapeXml(post.title)}</title>`,
            `<link>${escapeXml(url)}</link>`,
            `<guid isPermaLink="false">post-${post.id}</guid>`,
            Number.isNaN(date.getTime()) ? "" : `<pubDate>${date.toUTCString()}</pubDate>`,
            post.category?.name ? `<category>${escapeXml(post.category.name)}</category>` : "",
            `<description>${escapeXml(post.summary || plainExcerpt(post.content ?? "", 300))}</description>`,
            "</item>",
        ].join("");
    });
    const feed = `<?xml version="1.0" encoding="UTF-8"?>
<rss version="2.0" xmlns:atom="http://www.w3.org/2005/Atom"><channel><title>${escapeXml(siteName)}</title><link>${escapeXml(site)}</link><description>${escapeXml(description)}</description><language>vi</language><atom:link href="${escapeXml(site)}/rss.xml" rel="self" type="application/rss+xml"/>${items.join("")}</channel></rss>`;
    return new Response(feed, {
        headers: { "Content-Type": "application/rss+xml; charset=utf-8", "Cache-Control": "public, max-age=300" },
    });
}
