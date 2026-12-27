"use client";

import { useEffect } from "react";
import { recordPostView, recordReadingProgress } from "@/services/postService";
import { refreshReaderData } from "@/components/common/readerCache";

export function useReadingProgress(postId?: number, userId?: number) {
    useEffect(() => {
        if (!postId) return;
        let cancelled = false;
        let recorded = false;
        let lastProgress = 0;
        let timeout: ReturnType<typeof setTimeout> | undefined;
        const saveProgress = async () => {
            if (cancelled || !recorded || !userId) return;
            const article = document.getElementById("article-content");
            if (!article) return;
            const bounds = article.getBoundingClientRect();
            if (bounds.height <= 0) return;
            const progress = Math.min(100, Math.max(0, Math.round((window.innerHeight - bounds.top) / bounds.height * 100)));
            if (progress < lastProgress + 10 && progress !== 100 || progress <= lastProgress) return;
            try {
                if (!await recordReadingProgress(postId, progress)) return;
                lastProgress = Math.max(lastProgress, progress);
                void refreshReaderData().catch(() => undefined);
            } catch {
                return;
            }
        };
        const onScroll = () => {
            if (timeout) return;
            timeout = setTimeout(() => { timeout = undefined; void saveProgress(); }, 1000);
        };
        void recordPostView(postId).then(success => {
            recorded = success;
            if (success && userId && !cancelled) void refreshReaderData().catch(() => undefined);
            if (!cancelled) onScroll();
        }).catch(() => {});
        window.addEventListener("scroll", onScroll, { passive: true });
        return () => {
            cancelled = true;
            if (timeout) clearTimeout(timeout);
            window.removeEventListener("scroll", onScroll);
        };
    }, [postId, userId]);
}
