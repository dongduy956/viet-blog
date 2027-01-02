"use client";

import dynamic from "next/dynamic";
import React, { useRef, useState } from "react";
import { useLanguage } from "@/contexts/LanguageContext";
import { isInternalUrl, type ActionCard } from "@/libs/assistantChat";
import { AssistantReferenceLink, FOCUS_RING } from "./AssistantReferenceLink";

const ShortLinkQr = dynamic(() => import("@/app/admin/short-links/ShortLinkQr").then(module => module.ShortLinkQr));

const BUTTON = `min-h-11 cursor-pointer rounded-xl px-4 font-semibold transition-colors ${FOCUS_RING}`;
const SECONDARY = `${BUTTON} border border-(--border-subtle) text-foreground hover:bg-(--surface-muted)`;
const DANGER_TEXT = "text-[#dc2626] dark:text-[#f87171]";

interface AssistantActionCardProps {
    card: ActionCard;
    onConfirm: () => void;
    onCancel: () => void;
    onOpenPage: () => void;
}

/** Shows exactly what a change will do. Nothing happens before the person presses Confirm here. */
export function AssistantActionCard({ card, onConfirm, onCancel, onOpenPage }: AssistantActionCardProps) {
    const { dict: { assistant: text, adminShortLinks: links } } = useLanguage();
    const [showQr, setShowQr] = useState(false);
    const [linkCopy, setLinkCopy] = useState<"copied" | "copyFailed" | null>(null);
    const saved = card.result?.references?.find(ref => /^\/s\/[a-z0-9-]+$/i.test(ref.url));
    const cardRef = useRef<HTMLDivElement>(null);
    const [copyNote, setCopyNote] = useState<"copied" | "copyFailed" | null>(null);
    const { status, title, details = [], dangerous, result, problem } = card;
    const secret = result?.secret;

    const decide = (action: () => void) => {
        action();
        // The pressed button is about to disappear; keep the keyboard on this card.
        cardRef.current?.focus();
    };

    const copySecret = async () => {
        try {
            await navigator.clipboard.writeText(secret!);
            setCopyNote("copied");
        } catch {
            setCopyNote("copyFailed");
        }
    };

    return (
        <div
            ref={cardRef}
            role="group"
            aria-label={title}
            tabIndex={-1}
            className={`space-y-2.5 rounded-xl border px-3.5 py-3 ${FOCUS_RING} ${dangerous && status === "waiting" ? "border-[#dc2626] dark:border-[#f87171]" : "border-(--border-subtle)"}`}
        >
            <p className="font-semibold wrap-anywhere">{title}</p>
            {details.length > 0 && (
                <ul
                    tabIndex={0}
                    aria-label={title}
                    className={`max-h-48 space-y-1 overflow-y-auto overscroll-contain text-text-secondary ${FOCUS_RING}`}
                >
                    {details.map((detail, index) => (
                        <li key={index} className="wrap-anywhere whitespace-pre-wrap">{detail}</li>
                    ))}
                </ul>
            )}

            <div role="status" className="wrap-anywhere whitespace-pre-wrap empty:hidden">
                {status === "running" && text.actionRunning}
                {status === "cancelled" && text.actionCancelled}
                {status === "done" && <span className="font-semibold text-primary-ink">{result?.message}</span>}
                {status === "partial" && <span className={DANGER_TEXT}>{result?.message}</span>}
                {problem && <span className={DANGER_TEXT}>{problem}</span>}
            </div>

            {status === "done" && saved && (
                <div className="flex flex-wrap items-center gap-2">
                    <button type="button" className={SECONDARY} onClick={async () => {
                        try {
                            const url = /^https?:\/\//i.test(saved.title) ? saved.title : window.location.origin + saved.url;
                            await navigator.clipboard.writeText(url);
                            setLinkCopy("copied");
                        } catch {
                            setLinkCopy("copyFailed");
                        }
                    }}>{links.copy}</button>
                    <button type="button" className={SECONDARY} onClick={() => setShowQr(true)}>{links.qr}</button>
                    <span role="status" className="text-xs text-text-secondary">{linkCopy && links[linkCopy]}</span>
                    {showQr && <ShortLinkQr link={{ code: saved.url.slice(3), shortUrl: saved.title }}
                        title={links.qr} onClose={() => setShowQr(false)} />}
                </div>
            )}

            {secret && (
                <div className="space-y-2">
                    <code className="block rounded-lg bg-(--surface-muted) px-3 py-2 wrap-anywhere select-all">{secret}</code>
                    <p className="text-xs text-text-secondary">{text.secretNote}</p>
                    <div className="flex items-center gap-3">
                        <button type="button" onClick={copySecret} className={SECONDARY}>{text.copy}</button>
                        <span role="status" className="text-xs text-text-secondary">{copyNote && text[copyNote]}</span>
                    </div>
                </div>
            )}

            {result?.references?.filter(reference => isInternalUrl(reference.url)).map(reference => (
                <AssistantReferenceLink key={reference.url} reference={reference} onOpenPage={onOpenPage} />
            ))}

            {status === "waiting" && (
                <div className="flex flex-wrap gap-2">
                    <button
                        type="button"
                        onClick={() => decide(onConfirm)}
                        className={`${BUTTON} text-white ${dangerous ? "bg-[#dc2626] hover:bg-[#b91c1c]" : "bg-primary hover:bg-(--primary-hover) active:bg-(--primary-active)"}`}
                    >
                        {text.confirm}
                    </button>
                    <button type="button" onClick={() => decide(onCancel)} className={SECONDARY}>{text.cancel}</button>
                </div>
            )}
        </div>
    );
}
