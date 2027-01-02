import type { PostDto, PublicUserProfileMessage } from "@/libs/api";

export const AVATAR_PLACEHOLDER = "/images/avatar-placeholder.svg";

export interface PublicAuthorView {
    id: string;
    numericId: number;
    username: string;
    name: string;
    avatar: string;
    role: string;
    bio: string;
    location: string;
    topics: string;
    articlesCount: number;
    followersCount: string;
    mainTopicsCount: number;
    isVerified: boolean;
    socials?: { facebook?: string; instagram?: string; youtube?: string; linkedin?: string };
}

export interface PublicPostView {
    id: string;
    numericId: number;
    slug: string;
    title: string;
    summary: string;
    content: string;
    coverImage: string;
    authorId: number;
    author: PublicAuthorView;
    category: { id: string; name: string; slug: string; color: string; bg: string; icon: string };
    publishedAt: string;
    readingTimeMinutes: number;
    views: number;
    viewCount: number;
    likes: number;
    isFeatured: boolean;
    progress: number;
    tags: string[];
}

export function mapPublicAuthor(author: PublicUserProfileMessage): PublicAuthorView {
    return {
        id: String(author.id), numericId: author.id, username: author.username,
        name: author.displayName || author.username, avatar: author.avatarUrl || AVATAR_PLACEHOLDER,
        role: "Tác giả", bio: author.bio || "", location: "", topics: author.bio || "",
        articlesCount: 0, followersCount: String(author.followerCount ?? 0),
        mainTopicsCount: 0, isVerified: false,
    };
}

export function mapPublicPost(post: PostDto, author?: PublicUserProfileMessage,
    mediaUrls?: Record<number, string>): PublicPostView {
    const authorView = author ? mapPublicAuthor(author) : {
        id: String(post.authorId), numericId: post.authorId, username: String(post.authorId),
        name: "", avatar: AVATAR_PLACEHOLDER, role: "Tác giả", bio: "", location: "", topics: "",
        articlesCount: 0, followersCount: "0", mainTopicsCount: 0, isVerified: false,
    };
    return {
        id: String(post.id), numericId: post.id, slug: post.slug, title: post.title,
        summary: post.summary || "", content: post.content || "", authorId: post.authorId,
        coverImage: mediaUrls?.[post.coverMediaId ?? 0] || getFallbackCover(post.id),
        author: authorView,
        category: { id: String(post.category?.id ?? 0), name: post.category?.name || "",
            slug: post.category?.slug || "", color: "emerald", bg: "bg-emerald-50 text-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-300", icon: "🍃" },
        publishedAt: formatPublishedDate(post), readingTimeMinutes: Math.max(1, post.readingTimeMinutes ?? 1),
        views: post.viewCount ?? 0, viewCount: post.viewCount ?? 0, likes: post.saveCount ?? 0,
        isFeatured: post.isFeatured ?? false, progress: post.readingProgress ?? 0,
        tags: post.tags?.map(tag => "#" + tag.name) ?? [],
    };
}

export function readingTimeRanges(value: string): string[] {
    if (value === "under-5") return ["<5"];
    if (value === "over-10") return [">10"];
    return value === "5-10" ? ["5-10"] : [];
}

export function paginationPages(currentPage: number, totalPages: number): number[] {
    const start = Math.max(1, Math.min(currentPage - 2, totalPages - 4));
    return Array.from({ length: Math.min(5, Math.max(1, totalPages)) }, (_, index) => start + index);
}

export function getFallbackCover(postId: number) {
    void postId;
    return "/images/post-placeholder.svg";
}

export function formatPublishedDate(post: Pick<PostDto, "publishedAt" | "createdAt">) {
    const value = post.publishedAt || post.createdAt;
    const date = new Date(value);
    if (Number.isNaN(date.getTime())) return "";
    return new Intl.DateTimeFormat("vi-VN", {
        day: "2-digit",
        month: "2-digit",
        year: "numeric",
        // The same day on the server and in every browser.
        timeZone: "Asia/Ho_Chi_Minh",
    }).format(date);
}

export function getInitials(name: string) {
    return name
        .trim()
        .split(/\s+/)
        .slice(-2)
        .map((part) => part[0]?.toUpperCase() ?? "")
        .join("") || "VB";
}

export function authorHref(author: Pick<PublicUserProfileMessage, "username" | "id"> | null | undefined, authorId: number) {
    return `/authors/${author?.username || author?.id || authorId}`;
}
