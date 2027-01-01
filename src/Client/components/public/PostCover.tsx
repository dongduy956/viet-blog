"use client";

import React from "react";
import Image from "next/image";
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
        <Image
            fill
            unoptimized
            src={data?.url || getFallbackCover(postId)}
            alt={alt}
            className={`object-cover ${className}`}
        />
    );
}
