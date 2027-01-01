"use client";

import React, { useEffect, useRef, useState } from "react";
import Link from "next/link";
import { ArrowRightOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { nextLength, visibleText, type ChatMessage } from "@/libs/assistantChat";

export const FOCUS_RING = "focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-ink";

interface AssistantMessageProps {
    message: ChatMessage;
    animate: boolean;
    onOpenPost: () => void;
}

/** An answer that appears word by word, followed by the posts it mentions. */
export function AssistantMessage({ message, animate, onOpenPost }: AssistantMessageProps) {
    const { dict } = useLanguage();
    const total = message.text.length;
    const [shown, setShown] = useState(animate ? 0 : total);
    const lastFrameRef = useRef(0);

    useEffect(() => {
        if (shown >= total) {
            lastFrameRef.current = 0;
            return;
        }
        const frame = requestAnimationFrame(now => {
            const reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
            const elapsed = lastFrameRef.current ? now - lastFrameRef.current : 16;
            lastFrameRef.current = now;
            setShown(reducedMotion ? total : nextLength(shown, total, elapsed));
        });
        return () => cancelAnimationFrame(frame);
    }, [shown, total]);

    return (
        <div data-message className="max-w-[92%] space-y-2 self-start">
            <p className="w-fit rounded-2xl rounded-bl-md bg-(--surface-muted) px-3.5 py-2.5 wrap-anywhere whitespace-pre-wrap">
                {visibleText(message.text, Math.floor(shown))}
                {message.incomplete && "…"}
            </p>
            {shown >= total && message.references?.map(reference => (
                <Link
                    key={reference.url}
                    href={reference.url}
                    onClick={onOpenPost}
                    className={`flex min-h-11 items-center gap-3 rounded-xl border border-(--border-subtle) px-3.5 py-2.5 text-foreground! transition-colors hover:border-primary-ink hover:bg-(--primary-light) ${FOCUS_RING}`}
                >
                    <span className="min-w-0 flex-1">
                        <span className="sr-only">{dict.assistant.readPost}: </span>
                        <span className="line-clamp-2 font-semibold wrap-anywhere">{reference.title}</span>
                        {reference.detail && (
                            <span className="mt-0.5 block text-xs text-text-secondary">{reference.detail}</span>
                        )}
                    </span>
                    <ArrowRightOutlined aria-hidden className="shrink-0 text-primary-ink!" />
                </Link>
            ))}
        </div>
    );
}
