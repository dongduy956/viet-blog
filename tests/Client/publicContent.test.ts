import { describe, expect, test } from "bun:test";
import type { PostDto, PublicUserProfileMessage } from "../../src/Client/libs/api/types";
import { normalizeApiData } from "../../src/Client/libs/api/normalize";
import {
    AVATAR_PLACEHOLDER,
    mapPublicAuthor,
    mapPublicPost,
    paginationPages,
    readingTimeRanges,
} from "../../src/Client/libs/publicContent";

const author: PublicUserProfileMessage = {
    id: 710003, username: "demo.author01", displayName: "Demo author",
    avatarUrl: "http://localhost:5103/uploads/avatar.png", bio: "From API",
    createdAt: "2026-09-01T00:00:00Z", followerCount: 9, followingCount: 2,
};
const post: PostDto = {
    id: 730001, authorId: author.id, coverMediaId: 740001,
    title: "API title", slug: "api-title", summary: "API summary",
    content: "# Actual article\n\nActual body", status: "published",
    readingTimeMinutes: 6, viewCount: 42, saveCount: 11, readingProgress: 75,
    isFeatured: true, publishedAt: "2026-09-20T00:00:00Z",
    createdAt: "2026-09-01T00:00:00Z", updatedAt: "2026-09-20T00:00:00Z",
    tags: [{ id: 720201, name: "API tag", slug: "api-tag", description: "", isActive: true }],
    series: [],
};

describe("public content adapters", () => {
    test("uses actual article, author, media and engagement values", () => {
        const view = mapPublicPost(post, author, { 740001: "http://localhost:5103/uploads/post.png" });
        expect(view.title).toBe(post.title);
        expect(view.content).toBe(post.content);
        expect(view.coverImage).toBe("http://localhost:5103/uploads/post.png");
        expect(view.author.name).toBe(author.displayName);
        expect(view.author.followersCount).toBe("9");
        expect(view.views).toBe(42);
        expect(view.likes).toBe(11);
        expect(view.progress).toBe(75);
        expect(view.tags).toEqual(["#API tag"]);
    });

    test("uses neutral placeholders, not fictional authors or article bodies", () => {
        const view = mapPublicPost({ ...post, content: "", summary: "", tags: [] });
        expect(view.author.numericId).toBe(author.id);
        expect(view.author.name).toBe("");
        expect(view.author.avatar).toBe(AVATAR_PLACEHOLDER);
        expect(view.coverImage).toBe("/images/post-placeholder.svg");
        expect(view.content).toBe("");
        expect(view.summary).toBe("");
        expect(view.tags).toEqual([]);
        expect(mapPublicAuthor({ ...author, avatarUrl: null }).avatar).toBe(AVATAR_PLACEHOLDER);
    });

    test("maps reading filters to backend ranges", () => {
        expect(readingTimeRanges("all")).toEqual([]);
        expect(readingTimeRanges("under-5")).toEqual(["<5"]);
        expect(readingTimeRanges("5-10")).toEqual(["5-10"]);
        expect(readingTimeRanges("over-10")).toEqual([">10"]);
    });

    test("paginates against actual API totals", () => {
        expect(paginationPages(1, 1)).toEqual([1]);
        expect(paginationPages(1, 2)).toEqual([1, 2]);
        expect(paginationPages(1, 30)).toEqual([1, 2, 3, 4, 5]);
        expect(paginationPages(10, 30)).toEqual([8, 9, 10, 11, 12]);
        expect(paginationPages(30, 30)).toEqual([26, 27, 28, 29, 30]);
    });
});

describe("protobuf JSON numbers", () => {
    test("preserves numeric gateway responses for identity comparisons", () => {
        const data = {
            totalPosts: 241, posts: [{ id: 730001, authorId: 710003, viewCount: 42 }],
            postIds: [730001], userIds: [710003], categories: [{ postCount: 30, parentId: 720001 }],
            username: "007", content: "123", value: "24", code: "000123", postId: null,
        };
        const normalized = normalizeApiData(data);

        expect(normalized).toEqual(data);
        expect(typeof normalized.posts[0].id).toBe("number");
        expect(new Set(normalized.postIds).has(normalized.posts[0].id)).toBe(true);
    });

    test("normalizes nested 64-bit fields and ID arrays for identity comparisons", () => {
        const data = normalizeApiData({
            totalPosts: "241", posts: [{ id: "730001", authorId: "710003", viewCount: "42" }],
            postIds: ["730001"], userIds: ["710003"], categories: [{ postCount: "30", parentId: "720001" }],
        });
        expect(data.totalPosts).toBe(241);
        expect(data.posts[0].id).toBe(730001);
        expect(data.posts[0].authorId).toBe(710003);
        expect(new Set(data.postIds).has(data.posts[0].id)).toBe(true);
        expect(data.categories[0].postCount).toBe(30);
        expect(data.categories[0].parentId).toBe(720001);
    });

    test("preserves text, settings, nulls and integers outside JS safe range", () => {
        const data = { username: "007", content: "123", value: "24", code: "000123",
            id: "9223372036854775807", postId: null, progress: 75 };
        expect(normalizeApiData(data)).toEqual(data);
        expect(normalizeApiData({ id: "not-numeric" })).toEqual({ id: "not-numeric" });
    });

    test("handles empty protobuf response objects where repeated fields are omitted", () => {
        const emptyResponse = normalizeApiData({});
        expect(emptyResponse).toEqual({});
        const pages = [emptyResponse];
        const posts = pages.flatMap(page => (Array.isArray(page?.posts) ? page.posts : []));
        const uniquePosts = Array.from(new Map(posts.filter(Boolean).map(item => [item.id, item])).values());
        expect(uniquePosts).toEqual([]);
    });
});

