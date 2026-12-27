"use client";

import useSWR from "swr";
import { useCallback } from "react";

const STORAGE_KEY = "app:recent-searches";

function loadKeywords(): string[] {
    try {
        const value: unknown = JSON.parse(localStorage.getItem(STORAGE_KEY) ?? "[]");
        return Array.isArray(value) ? value.filter((item): item is string => typeof item === "string").slice(0, 6) : [];
    } catch { return []; }
}

export function useRecentSearches() {
    const { data = [], mutate } = useSWR<string[]>(STORAGE_KEY, loadKeywords, { fallbackData: [] });
    const setKeywords = useCallback((keywords: string[]) => {
        try { localStorage.setItem(STORAGE_KEY, JSON.stringify(keywords)); } catch { return; }
        void mutate(keywords, false);
    }, [mutate]);
    const remember = useCallback((keyword: string) => {
        const trimmed = keyword.trim();
        if (trimmed) setKeywords([trimmed, ...loadKeywords().filter(item => item !== trimmed)].slice(0, 6));
    }, [setKeywords]);
    return { keywords: data, clear: () => setKeywords([]), remember };
}
