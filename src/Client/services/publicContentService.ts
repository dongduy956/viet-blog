import { usePrivateApi, usePublicApi } from "@/libs/api";

export interface PublicCategoryStatistic {
    id: number;
    name: string;
    slug: string;
    description: string;
    parentId: number;
    sortOrder: number;
    postCount: number;
    authorCount: number;
}

export interface PublicTagStatistic {
    id: number;
    name: string;
    slug: string;
    postCount: number;
}

export interface PublicAuthorStatistic {
    authorId: number;
    postCount: number;
    viewCount: number;
    topicCount: number;
}

export interface PublicContentOverview {
    totalPosts: number;
    totalAuthors: number;
    totalViews: number;
    categories: PublicCategoryStatistic[];
    tags: PublicTagStatistic[];
    authors: PublicAuthorStatistic[];
    facets: { key: string; postCount: number }[];
}

export interface ReaderDashboard {
    readCount: number;
    readingMinutes: number;
    previousReadCount: number;
    previousReadingMinutes: number;
    savedCount: number;
    newSavedCount: number;
    completedCount: number;
    pendingComments?: number;
    approvedComments?: number;
    unfinishedPosts?: { postId: number; slug: string; title: string; readingProgress?: number }[];
    days: {
        date: string;
        postCount: number;
        readingMinutes: number;
        completedCount?: number;
        savedCount?: number;
        commentCount?: number;
    }[];
    categories: { id: number; name: string; postCount: number }[];
    activities: { type: string; postId: number; slug: string; title: string; coverMediaId: number; occurredAt: string }[];
}

export function usePublicContentOverview(params?: { authorId?: number; categorySlug?: string }, enabled = true) {
    const query = new URLSearchParams();
    if (params?.authorId) query.set("authorId", String(params.authorId));
    if (params?.categorySlug) query.set("categorySlug", params.categorySlug);
    return usePublicApi<PublicContentOverview>(enabled ? `/api/posts/overview?${query}` : null);
}

export function useReaderDashboard(days = 30, enabled = true) {
    return usePrivateApi<ReaderDashboard>(enabled ? `/api/posts/reader-dashboard?days=${days}` : null);
}
