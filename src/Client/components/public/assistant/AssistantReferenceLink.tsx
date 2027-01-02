"use client";

import React from "react";
import Link from "next/link";
import { ArrowRightOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import type { AssistantReference } from "@/services/assistantService";

export const FOCUS_RING = "focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-ink";

interface AssistantReferenceLinkProps {
    reference: AssistantReference;
    onOpenPage: () => void;
}

export function AssistantReferenceLink({ reference, onOpenPage }: AssistantReferenceLinkProps) {
    const { dict } = useLanguage();
    return (
        <Link
            href={reference.url}
            prefetch={reference.url.startsWith("/s/") ? false : undefined}
            onClick={onOpenPage}
            className={`flex min-h-11 items-center gap-3 rounded-xl border border-(--border-subtle) px-3.5 py-2.5 text-foreground! transition-colors hover:border-primary-ink hover:bg-(--primary-light) ${FOCUS_RING}`}
        >
            <span className="min-w-0 flex-1">
                <span className="sr-only">{dict.assistant.openPage}: </span>
                <span className="line-clamp-2 font-semibold wrap-anywhere">{reference.title}</span>
                {reference.detail && (
                    <span className="mt-0.5 block text-xs text-text-secondary">{reference.detail}</span>
                )}
            </span>
            <ArrowRightOutlined aria-hidden className="shrink-0 text-primary-ink!" />
        </Link>
    );
}
