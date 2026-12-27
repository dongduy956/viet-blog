"use client";

import React from "react";
import Link from "next/link";
import {
    BookOutlined,
    ClockCircleOutlined,
    EyeOutlined,
    UserOutlined,
} from "@ant-design/icons";
import type { PostDto } from "@/libs/api";
import { formatPublishedDate } from "@/libs/publicContent";
import { usePublicAuthor } from "@/services/userService";
import { AuthorAvatar } from "./AuthorAvatar";
import { PostCover } from "./PostCover";
import { useLanguage } from "@/contexts/LanguageContext";

interface PublicPostCardProps {
    post: PostDto;
    saved?: boolean;
    onToggleSaved?: (post: PostDto) => void;
    compact?: boolean;
}

export function PublicPostCard({ post, saved, onToggleSaved, compact = false }: PublicPostCardProps) {
    const { dict } = useLanguage();
    const { data: author } = usePublicAuthor(post.authorId);
    const authorName = author?.displayName || author?.username || `${dict.common.authors} #${post.authorId}`;

    return (
        <article className="group overflow-hidden rounded-2xl border border-[#e6e9e7] bg-white shadow-2xs transition hover:-translate-y-0.5 hover:shadow-md hover:border-[#235c52]/30 dark:hover:border-[#34d399]/30 dark:border-[#1e2836] dark:bg-[#131922]">
            <Link href={`/posts/${post.slug}`} className={`relative block overflow-hidden ${compact ? "h-36" : "h-48"}`}>
                <PostCover
                    postId={post.id}
                    mediaId={post.coverMediaId}
                    alt={post.title}
                    className="transition duration-500 group-hover:scale-105"
                />
                {post.isFeatured && (
                    <span className="absolute left-3 top-3 rounded-full bg-[#235c52] px-2.5 py-1 text-[10px] font-bold uppercase tracking-wide text-white">
                        {dict.postDetail.featuredBadge}
                    </span>
                )}
            </Link>

            <div className="space-y-3 p-4">
                <div className="flex items-center justify-between gap-3">
                    {post.category ? (
                        <Link
                            href={`/categories/${post.category.slug}`}
                            className="text-[11px] font-bold uppercase tracking-wide text-[#235c52] hover:text-[#1b4941] dark:text-[#34d399]"
                        >
                            {post.category.name}
                        </Link>
                    ) : (
                        <span className="text-[11px] font-semibold uppercase tracking-wide text-slate-400">{dict.common.uncategorized}</span>
                    )}
                    {onToggleSaved && (
                        <button
                            type="button"
                            aria-label={saved ? dict.common.unsavePost : dict.common.savePost}
                            onClick={() => onToggleSaved(post)}
                            className={`rounded-full p-2 transition cursor-pointer ${
                                saved
                                    ? "bg-[#eef5f3] text-[#235c52] dark:bg-[#17202c] dark:text-[#34d399]"
                                    : "bg-slate-100 text-slate-500 hover:text-[#235c52] dark:bg-[#17202c] dark:text-slate-300 dark:hover:text-[#34d399]"
                            }`}
                        >
                            <BookOutlined />
                        </button>
                    )}
                </div>

                <Link href={`/posts/${post.slug}`} className="block no-underline">
                    <h2 className="line-clamp-2 text-lg font-extrabold leading-snug text-slate-900 transition group-hover:text-[#235c52] dark:text-white dark:group-hover:text-[#34d399]">
                        {post.title}
                    </h2>
                </Link>
                {post.summary && (
                    <p className="line-clamp-2 text-sm leading-relaxed text-slate-600 dark:text-slate-300">{post.summary}</p>
                )}

                <div className="flex items-center justify-between gap-3 border-t border-[#e6e9e7] pt-3 text-xs text-slate-500 dark:border-[#1e2836] dark:text-slate-400">
                    <Link href={`/authors/${author?.username || post.authorId}`} className="flex min-w-0 items-center gap-2 no-underline">
                        <AuthorAvatar name={authorName} src={author?.avatarUrl} size={30} />
                        <span className="truncate font-semibold text-slate-700 dark:text-slate-200">{authorName}</span>
                    </Link>
                    <div className="flex flex-shrink-0 items-center gap-2">
                        <span className="flex items-center gap-1"><ClockCircleOutlined /> {Math.max(1, post.readingTimeMinutes)} {dict.common.minutes}</span>
                        <span className="hidden items-center gap-1 sm:flex"><EyeOutlined /> {post.viewCount}</span>
                    </div>
                </div>
                <div className="flex items-center gap-1 text-[11px] text-slate-400">
                    <UserOutlined /> {formatPublishedDate(post)}
                </div>
            </div>
        </article>
    );
}
