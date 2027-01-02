"use client";

import React from "react";
import { MediaImage } from "@/components/common/MediaImage";
import { getInitials } from "@/libs/publicContent";

interface AuthorAvatarProps {
    name: string;
    src?: string | null;
    size?: number;
    className?: string;
}

export function AuthorAvatar({ name, src, size = 40, className = "" }: AuthorAvatarProps) {
    if (src) {
        return (
            <MediaImage
                src={src}
                alt={name}
                width={size}
                height={size}
                className={`rounded-full object-cover bg-slate-100 dark:bg-slate-800 ${className}`}
            />
        );
    }

    return (
        <span
            aria-label={name}
            className={`inline-flex items-center justify-center rounded-full bg-emerald-100 text-emerald-800 dark:bg-emerald-950 dark:text-emerald-200 font-bold ${className}`}
            style={{ width: size, height: size, minWidth: size }}
        >
            {getInitials(name)}
        </span>
    );
}
