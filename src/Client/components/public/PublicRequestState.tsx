"use client";

import React from "react";
import { getApiErrorMessage } from "@/libs/api";
import { PublicError } from "./PublicState";
import { useLanguage } from "@/contexts/LanguageContext";

export function PublicRequestState({ loading, error, empty, onRetry }: {
    loading?: boolean;
    error?: unknown;
    empty?: boolean;
    onRetry?: () => void;
}) {
    const { dict } = useLanguage();
    if (error) return <PublicError message={getApiErrorMessage(error, dict.common.cannotLoadData)} onRetry={onRetry} />;
    if (loading) return <p role="status" className="py-6 text-center text-sm text-slate-500 dark:text-slate-400">{dict.common.loadingData}</p>;
    if (empty) return <p role="status" className="py-6 text-center text-sm text-slate-500 dark:text-slate-400">{dict.common.noData}</p>;
    return null;
}
