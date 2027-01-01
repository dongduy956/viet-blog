"use client";

import React, { useEffect, useRef, useState } from "react";
import { nextLength, visibleText, type ChatMessage } from "@/libs/assistantChat";
import { AssistantActionCard } from "./AssistantActionCard";
import { AssistantReferenceLink } from "./AssistantReferenceLink";

interface AssistantMessageProps {
    message: ChatMessage;
    animate: boolean;
    onOpenPage: () => void;
    onConfirm: (index: number) => void;
    onCancel: (index: number) => void;
}

/** An answer that appears word by word, followed by the changes it prepared and the pages it mentions. */
export function AssistantMessage({ message, animate, onOpenPage, onConfirm, onCancel }: AssistantMessageProps) {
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
            {(message.text || message.incomplete) && (
                <p className="w-fit rounded-2xl rounded-bl-md bg-(--surface-muted) px-3.5 py-2.5 wrap-anywhere whitespace-pre-wrap">
                    {visibleText(message.text, Math.floor(shown))}
                    {message.incomplete && "…"}
                </p>
            )}
            {shown >= total && message.actions?.map((card, index) => (
                <AssistantActionCard
                    key={index}
                    card={card}
                    onConfirm={() => onConfirm(index)}
                    onCancel={() => onCancel(index)}
                    onOpenPage={onOpenPage}
                />
            ))}
            {shown >= total && message.references?.map(reference => (
                <AssistantReferenceLink key={reference.url} reference={reference} onOpenPage={onOpenPage} />
            ))}
        </div>
    );
}
