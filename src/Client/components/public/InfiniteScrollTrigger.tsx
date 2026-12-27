"use client";

import { useEffect, useRef } from "react";
import { useLanguage } from "@/contexts/LanguageContext";

interface InfiniteScrollTriggerProps {
    hasMore: boolean;
    loading: boolean;
    onLoadMore: () => void;
    error?: unknown;
}

export function InfiniteScrollTrigger({ hasMore, loading, onLoadMore, error }: InfiniteScrollTriggerProps) {
    const { dict } = useLanguage();
    const target = useRef<HTMLDivElement>(null);
    useEffect(() => {
        if (!hasMore || loading || error || !target.current || typeof IntersectionObserver === "undefined") return;
        const observer = new IntersectionObserver(entries => {
            if (entries.some(entry => entry.isIntersecting)) onLoadMore();
        }, { rootMargin: "400px" });
        observer.observe(target.current);
        return () => observer.disconnect();
    }, [hasMore, loading, error, onLoadMore]);
    if (!hasMore && !loading && !error) return null;
    return (
        <div ref={target} className="flex justify-center py-8" aria-live="polite">
            <button type="button" disabled={loading} onClick={onLoadMore}
                className="rounded-xl border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 px-5 py-2 text-sm font-semibold text-slate-600 dark:text-slate-300 hover:bg-slate-50 dark:hover:bg-slate-800 transition-colors disabled:opacity-50 cursor-pointer">
                {loading ? dict.common.loadingMore : error ? dict.common.loadMoreFailed : dict.common.loadMore}
            </button>
        </div>
    );
}
