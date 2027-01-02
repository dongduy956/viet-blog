import type { Metadata } from "next";
import { cdnImageLoader, isCdnImage } from "./cdnImage";

/** Plain text for a description, without Markdown signs and cut at a word. */
export function plainExcerpt(text: string, limit = 160) {
    const plain = text
        .replace(/```[\s\S]*?```/g, " ")
        .replace(/!\[[^\]]*\]\([^)]*\)/g, " ")
        .replace(/\[([^\]]*)\]\([^)]*\)/g, "$1")
        .replace(/<[^>]*>/g, " ")
        .replace(/^[#>\s*+-]+(?:\[[ xX]\]\s)?/gm, " ")
        .replace(/[*_`~|]/g, "")
        .replace(/\s+/g, " ")
        .trim();
    if (plain.length <= limit) return plain;
    const cut = plain.slice(0, limit - 1);
    const space = cut.lastIndexOf(" ");
    return `${(space > limit / 2 ? cut.slice(0, space) : cut).trimEnd()}…`;
}

export function escapeXml(text: string) {
    return text
        // XML has no way to write these characters, and one of them would break the whole feed.
        .replace(/[\u0000-\u0008\u000b\u000c\u000e-\u001f\ufffe\uffff]/g, "")
        .replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;")
        .replace(/"/g, "&quot;").replace(/'/g, "&apos;");
}

/** JSON inside a script element must not be able to close that element. */
export function jsonForScript(value: unknown) {
    return JSON.stringify(value).replace(/</g, "\\u003c");
}

export function pageMetadata({ title, description, path, siteName, image, article }: {
    title: string;
    description: string;
    path: string;
    siteName: string;
    image?: string;
    article?: { publishedTime?: string; modifiedTime?: string; author?: string; section?: string; tags?: string[] };
}): Metadata {
    if (image && isCdnImage(image)) image = cdnImageLoader({ src: image, width: 1600 });
    const shared = { title, description, url: path, siteName, locale: "vi_VN", ...(image ? { images: [image] } : {}) };
    return {
        title: { absolute: title },
        description,
        alternates: { canonical: path },
        openGraph: article ? {
            ...shared, type: "article",
            publishedTime: article.publishedTime, modifiedTime: article.modifiedTime,
            authors: article.author ? [article.author] : undefined, section: article.section, tags: article.tags,
        } : { ...shared, type: "website" },
        twitter: { card: image ? "summary_large_image" : "summary", title, description, ...(image ? { images: [image] } : {}) },
    };
}
