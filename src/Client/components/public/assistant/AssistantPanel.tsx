"use client";

import React, { useEffect, useRef, useState, useSyncExternalStore } from "react";
import { usePathname } from "next/navigation";
import { CloseOutlined, MessageOutlined, SendOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { subscribeToSession } from "@/hooks/useAuthSession";
import { tokenStorage } from "@/libs/api";
import { useSiteSettings } from "@/services/settingsService";
import { shouldSubmit, suggestionsFor, type ChatState } from "@/libs/assistantChat";
import { AssistantMessage } from "./AssistantMessage";
import { FOCUS_RING } from "./AssistantReferenceLink";

const MAX_QUESTION_LENGTH = 2000;
const ICON_BUTTON = `flex size-11 shrink-0 cursor-pointer items-center justify-center rounded-xl transition-colors ${FOCUS_RING}`;
const CHOICE = `min-h-11 w-full cursor-pointer rounded-xl border border-(--border-subtle) px-3.5 py-2.5 text-left text-sm text-foreground transition-colors hover:border-primary-ink hover:bg-(--primary-light) ${FOCUS_RING}`;

interface AssistantPanelProps {
    open: boolean;
    state: ChatState;
    onClose: () => void;
    onAsk: (question: string) => void;
    onRetry: () => void;
    onConfirmAction: (messageId: number, index: number) => void;
    onCancelAction: (messageId: number, index: number) => void;
}

export function AssistantPanel({ open, state, onClose, onAsk, onRetry, onConfirmAction, onCancelAction }: AssistantPanelProps) {
    const { dict } = useLanguage();
    const { siteName } = useSiteSettings();
    const text = dict.assistant;
    const pathname = usePathname();
    const token = useSyncExternalStore(subscribeToSession, tokenStorage.getAccessToken, () => null);
    const [draft, setDraft] = useState("");
    const dialogRef = useRef<HTMLDialogElement>(null);
    const logRef = useRef<HTMLDivElement>(null);
    const contentRef = useRef<HTMLDivElement>(null);
    const inputRef = useRef<HTMLTextAreaElement>(null);
    const followRef = useRef({ active: true, top: 0 });
    // Coming back from a page without the assistant must not play old answers again.
    const [lastOldId] = useState(() => state.messages.at(-1)?.id ?? 0);
    const lastMessage = state.messages.at(-1);
    const answering = lastMessage?.role === "assistant" && !state.error;

    useEffect(() => {
        const dialog = dialogRef.current;
        if (!dialog) return;
        if (open && !dialog.open) {
            // Wide screens keep the page readable next to the chat; phones use the whole screen.
            if (window.matchMedia("(min-width: 640px)").matches) dialog.show();
            else dialog.showModal();
            inputRef.current?.focus();
        } else if (!open && dialog.open) {
            dialog.close();
        }
    }, [open]);

    useEffect(() => {
        const log = logRef.current;
        const content = contentRef.current;
        if (!log || !content || !open) return;
        const follow = () => {
            if (!followRef.current.active) return;
            // A growing answer moves up until its first line reaches the top, so it can be read from the start.
            const answer = answering ? [...content.querySelectorAll<HTMLElement>("[data-message]")].at(-1) : null;
            log.scrollTop = Math.max(log.scrollTop, answer ? answer.offsetTop - 16 : log.scrollHeight);
            followRef.current.top = log.scrollTop;
        };
        const observer = new ResizeObserver(follow);
        observer.observe(content);
        return () => observer.disconnect();
    }, [open, answering]);

    const onScroll = (log: HTMLElement) => {
        const moved = Math.abs(log.scrollTop - followRef.current.top) > 2;
        const atEnd = log.scrollHeight - log.clientHeight - log.scrollTop < 8;
        // Someone who scrolls up is reading; leave the page where they put it.
        if (moved) followRef.current = { active: atEnd, top: log.scrollTop };
    };

    const ask = (send: () => void) => {
        followRef.current.active = true;
        send();
    };

    const submit = () => {
        const question = draft.trim();
        if (state.pending) return;
        if (question) {
            setDraft("");
            ask(() => onAsk(question));
        }
        inputRef.current?.focus();
    };

    return (
        <dialog
            ref={dialogRef}
            aria-labelledby="assistant-title"
            onClose={() => {
                if (open) onClose();
            }}
            onKeyDown={event => {
                if (event.key !== "Escape" || event.nativeEvent.isComposing) return;
                event.preventDefault();
                onClose();
            }}
            className="fixed inset-0 z-50 hidden h-dvh max-h-none w-full max-w-none translate-y-3 flex-col overflow-hidden bg-(--surface-card) text-foreground opacity-0 transition-[opacity,translate,display,overlay] transition-discrete duration-150 ease-in open:flex open:translate-y-0 open:opacity-100 open:duration-200 open:ease-out motion-reduce:transition-none sm:inset-auto sm:right-[calc(20px+env(safe-area-inset-right))] sm:bottom-[calc(20px+env(safe-area-inset-bottom))] sm:h-[min(600px,calc(100dvh-40px))] sm:w-96 sm:rounded-2xl sm:border sm:border-(--border-subtle) sm:shadow-xl print:hidden starting:open:translate-y-3 starting:open:opacity-0"
        >
            <header className="flex items-center gap-3 border-b border-(--border-subtle) py-2 pr-2 pl-4 pt-[calc(8px+env(safe-area-inset-top))] sm:pt-2">
                <MessageOutlined aria-hidden className="text-lg text-primary-ink!" />
                <h2 id="assistant-title" className="min-w-0 flex-1 truncate text-base font-bold">{text.title.replace("{siteName}", siteName)}</h2>
                <button
                    type="button"
                    aria-label={text.close}
                    onClick={onClose}
                    className={`${ICON_BUTTON} text-text-secondary hover:bg-(--surface-muted) hover:text-foreground`}
                >
                    <CloseOutlined aria-hidden />
                </button>
            </header>

            {/* Screen readers hear the finished answer once instead of every new word. */}
            <p role="status" className="sr-only">
                {state.pending ? text.thinking : answering && [lastMessage.text, ...(lastMessage.actions ?? []).map(card => card.title)].join("\n")}
            </p>

            <div
                ref={logRef}
                role="log"
                aria-live="off"
                aria-busy={state.pending}
                aria-label={text.title}
                tabIndex={0}
                onScroll={event => onScroll(event.currentTarget)}
                className="relative min-h-0 flex-1 overflow-y-auto overscroll-contain text-sm leading-relaxed focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-primary-ink"
            >
                <div ref={contentRef} className="flex flex-col gap-4 p-4">
                    {state.messages.length === 0 && (
                        <div className="space-y-2">
                            <p className="mb-4 text-base font-semibold">{text.greeting}</p>
                            {suggestionsFor(pathname, token).map(key => text[key]).map(suggestion => (
                                <button
                                    key={suggestion}
                                    type="button"
                                    className={CHOICE}
                                    onClick={() => {
                                        ask(() => onAsk(suggestion));
                                        // This button is about to disappear; keep the keyboard inside the panel.
                                        logRef.current?.focus();
                                    }}
                                >
                                    {suggestion}
                                </button>
                            ))}
                        </div>
                    )}

                    {state.messages.map(message => message.role === "user" ? (
                        <div
                            key={message.id}
                            data-message
                            className="max-w-[85%] self-end rounded-2xl rounded-br-md bg-primary px-3.5 py-2.5 wrap-anywhere whitespace-pre-wrap text-white"
                        >
                            {message.text}
                        </div>
                    ) : (
                        <AssistantMessage
                            key={message.id}
                            message={message}
                            animate={message.id > lastOldId}
                            onConfirm={index => onConfirmAction(message.id, index)}
                            onCancel={index => onCancelAction(message.id, index)}
                            onOpenPage={() => {
                                // On phones the panel covers the page the reader just opened.
                                if (dialogRef.current?.matches(":modal")) onClose();
                            }}
                        />
                    ))}

                    {state.pending && !answering && (
                        <p className="flex items-center gap-2.5 self-start text-text-secondary">
                            <span aria-hidden className="flex gap-1">
                                {[0, 150, 300].map(delay => (
                                    <span
                                        key={delay}
                                        style={{ animationDelay: `${delay}ms` }}
                                        className="size-1.5 animate-pulse rounded-full bg-primary-ink motion-reduce:animate-none"
                                    />
                                ))}
                            </span>
                            {text.thinking}
                        </p>
                    )}

                    {state.error && (
                        <div role="alert" className="space-y-2.5 self-start rounded-xl border border-(--border-subtle) px-3.5 py-3">
                            <p>{text[state.error]}</p>
                            <button
                                type="button"
                                onClick={() => {
                                    ask(onRetry);
                                    logRef.current?.focus();
                                }}
                                className={`min-h-11 cursor-pointer rounded-xl border border-(--border-subtle) px-4 font-semibold text-primary-ink transition-colors hover:bg-(--primary-light) ${FOCUS_RING}`}
                            >
                                {text.retry}
                            </button>
                        </div>
                    )}
                </div>
            </div>

            <form
                onSubmit={event => {
                    event.preventDefault();
                    submit();
                }}
                className="border-t border-(--border-subtle) p-3 pb-[calc(12px+env(safe-area-inset-bottom))] sm:pb-3"
            >
                <div className="flex items-end gap-2">
                    <label htmlFor="assistant-question" className="sr-only">{text.inputLabel}</label>
                    <textarea
                        ref={inputRef}
                        id="assistant-question"
                        rows={1}
                        maxLength={MAX_QUESTION_LENGTH}
                        value={draft}
                        placeholder={text.placeholder}
                        aria-describedby="assistant-privacy"
                        onChange={event => setDraft(event.target.value)}
                        onKeyDown={event => {
                            const { isComposing, keyCode, repeat } = event.nativeEvent;
                            const { key, shiftKey } = event;
                            if (key !== "Enter" || shiftKey) return;
                            if (!shouldSubmit({ key, shiftKey, isComposing, keyCode, repeat })) {
                                if (repeat && !isComposing) event.preventDefault();
                                return;
                            }
                            event.preventDefault();
                            submit();
                        }}
                        className="field-sizing-content max-h-28 min-h-11 min-w-0 flex-1 resize-none rounded-xl border border-(--border-subtle) bg-(--surface-card) px-3.5 py-2.5 text-base text-foreground placeholder:text-text-secondary focus-visible:outline-2 focus-visible:outline-primary-ink sm:text-sm sm:leading-6"
                    />
                    <button
                        type="submit"
                        aria-label={text.send}
                        aria-disabled={state.pending}
                        className={`${ICON_BUTTON} bg-primary text-white hover:bg-(--primary-hover) active:bg-(--primary-active) aria-disabled:cursor-not-allowed aria-disabled:opacity-50`}
                    >
                        <SendOutlined aria-hidden />
                    </button>
                </div>
                <p id="assistant-privacy" className="mt-2 text-xs leading-snug text-text-secondary">{text.privacy}</p>
            </form>
        </dialog>
    );
}
