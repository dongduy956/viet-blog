"use client";

import React from "react";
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
        <img
            src={data?.url || getFallbackCover(postId)}
            alt={alt}
            className={`h-full w-full object-cover ${className}`}
        />
    );
}
