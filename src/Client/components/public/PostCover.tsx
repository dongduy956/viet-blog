"use client";

import React from "react";
import { MediaImage } from "@/components/common/MediaImage";
import { useMediaFile } from "@/services/mediaService";
import { getFallbackCover } from "@/libs/publicContent";

interface PostCoverProps {
    postId: number;
    mediaId?: number | null;
    alt: string;
    className?: string;
}

export function PostCover({ postId, mediaId, alt, className = "" }: PostCoverProps) {
    const { data } = useMediaFile(mediaId);
    return (
        <MediaImage
            fill
            sizes="(min-width: 1024px) 33vw, (min-width: 640px) 50vw, 100vw"
            src={data?.url || getFallbackCover(postId)}
            alt={alt}
            className={`object-cover ${className}`}
        />
    );
}
