"use client";

import React from "react";
import { Button, Empty, Result, Skeleton } from "antd";
import { useLanguage } from "@/contexts/LanguageContext";

export function PublicLoadingGrid({ count = 6 }: { count?: number }) {
    return (
        <div className="grid gap-5 sm:grid-cols-2 lg:grid-cols-3">
            {Array.from({ length: count }, (_, index) => (
                <div key={index} className="rounded-2xl border border-slate-200 bg-white p-4 dark:border-slate-800 dark:bg-slate-900">
                    <Skeleton active paragraph={{ rows: 4 }} />
                </div>
            ))}
        </div>
    );
}

export function PublicError({ onRetry, message }: { onRetry?: () => void; message?: string }) {
    const { dict } = useLanguage();
    const displayMsg = message || dict.common.cannotLoadData;

    return (
        <Result
            status="error"
            title={dict.common.errorOccurred}
            subTitle={displayMsg}
            extra={onRetry ? <Button type="primary" onClick={onRetry}>{dict.common.retry}</Button> : undefined}
        />
    );
}

export function PublicEmpty({ description }: { description?: string }) {
    const { dict } = useLanguage();
    return <Empty description={description || dict.common.noData} className="py-16" />;
}
