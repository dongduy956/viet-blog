"use client";

import useSWR from "swr";
import type { PostDto } from "@/libs/api";
import { mapPublicPost } from "@/libs/publicContent";
import { usePublicAuthorProfiles } from "@/services/userService";
import { getMediaUrls } from "@/services/mediaService";

export function useMediaUrls(mediaIds: readonly number[]) {
    const ids = [...new Set(mediaIds.filter(id => id > 0))].sort((left, right) => left - right);
    return useSWR<Record<number, string>>(
        ids.length ? ["public-media-urls", ids.join(",")] : null,
        () => getMediaUrls(ids),
        { revalidateOnFocus: false, keepPreviousData: true, shouldRetryOnError: false },
    );
}

export function usePublicPostViews(posts?: readonly PostDto[]) {
    const list = posts ?? [];
    const authorIds = [...new Set(list.map(post => post.authorId))].sort((left, right) => left - right);
    const authors = usePublicAuthorProfiles(authorIds);
    const media = useMediaUrls(list.map(post => post.coverMediaId ?? 0));
    const authorMap = new Map(authors.data?.map(author => [author.id, author]) ?? []);
    return list.map(post => mapPublicPost(post, authorMap.get(post.authorId), media.data));
}
