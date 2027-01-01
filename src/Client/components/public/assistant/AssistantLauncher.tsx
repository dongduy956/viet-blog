"use client";

import React, { useEffect, useReducer, useRef, useState } from "react";
import dynamic from "next/dynamic";
import { usePathname } from "next/navigation";
import { mutate } from "swr";
import { MessageOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { refreshCursorFeeds } from "@/hooks/useCursorFeed";
import { ApiError, AUTH_CHANGED_EVENT, getApiErrorMessage, tokenStorage } from "@/libs/api";
import { tokenUserId } from "@/libs/jwt";
import {
    belongsToOther,
    chatReducer,
    errorKeyFor,
    historyFor,
    initialChatState,
    isAssistantPath,
    type ActionCard,
    type ChatAction,
} from "@/libs/assistantChat";
import { askAssistant, runAssistantAction, useAssistantStatus } from "@/services/assistantService";

const AssistantPanel = dynamic(() => import("./AssistantPanel").then(module => module.AssistantPanel), { ssr: false });

/** Lives in the root layout, so the conversation survives closing the panel and moving between pages. */
export function AssistantLauncher() {
    const { dict, locale } = useLanguage();
    const visible = isAssistantPath(usePathname());
    const { data: status } = useAssistantStatus(visible);
    const [state, dispatch] = useReducer(chatReducer, initialChatState);
    const [open, setOpen] = useState(false);
    const [loaded, setLoaded] = useState(false);
    const launcherRef = useRef<HTMLButtonElement>(null);
    const requestRef = useRef<AbortController | null>(null);
    const conversationRef = useRef(0);

    useEffect(() => {
        // The next person on this device must not see answers fetched with the previous account.
        let userId = tokenUserId(tokenStorage.getAccessToken());
        const onSessionChange = () => {
            const currentUserId = tokenUserId(tokenStorage.getAccessToken());
            if (belongsToOther(userId, currentUserId)) {
                requestRef.current?.abort();
                requestRef.current = null;
                conversationRef.current++;
                dispatch({ type: "reset" });
            }
            userId = currentUserId;
        };
        window.addEventListener(AUTH_CHANGED_EVENT, onSessionChange);
        window.addEventListener("storage", onSessionChange);
        return () => {
            window.removeEventListener(AUTH_CHANGED_EVENT, onSessionChange);
            window.removeEventListener("storage", onSessionChange);
        };
    }, []);

    const request = async (question: string, action: ChatAction) => {
        if (requestRef.current) return;
        const controller = new AbortController();
        requestRef.current = controller;
        dispatch(action);
        try {
            await askAssistant(
                { message: question, locale, history: historyFor(state.messages) },
                controller.signal,
                part => dispatch({ type: "part", part }),
            );
        } catch (error) {
            if (!controller.signal.aborted) dispatch({ type: "fail", error: errorKeyFor(error) });
        } finally {
            if (requestRef.current === controller) requestRef.current = null;
        }
    };

    const confirmAction = async (messageId: number, index: number) => {
        const card = state.messages.find(message => message.id === messageId)?.actions?.[index];
        if (card?.status !== "waiting") return;
        const conversation = conversationRef.current;
        const update = (change: Pick<ActionCard, "status" | "result" | "problem">) => {
            // Another account may have taken over while this was running, with its own messages.
            if (conversation === conversationRef.current) dispatch({ type: "action", messageId, index, change });
        };
        update({ status: "running" });
        try {
            const result = await runAssistantAction(card, locale);
            update({ status: result.partial ? "partial" : "done", result });
        } catch (error) {
            const status = error instanceof ApiError ? error.status : 0;
            if (status === 429) update({ status: "waiting", problem: dict.assistant.errorRate });
            else if (status >= 400 && status < 500)
                update({ status: "failed", problem: getApiErrorMessage(error, dict.assistant.actionFailed) });
            else update({ status: "unclear", problem: dict.assistant.actionUnclear });
        }
        // The page behind the chat may show what just changed, also when the outcome is unclear.
        void mutate(() => true);
        refreshCursorFeeds();
    };

    const close = () => {
        setOpen(false);
        // The button is hidden while the panel is open, so wait until it is back on the page.
        requestAnimationFrame(() => launcherRef.current?.focus());
    };

    if (!visible || !status?.available) return null;

    return (
        <>
            <button
                ref={launcherRef}
                type="button"
                aria-label={dict.assistant.open}
                aria-haspopup="dialog"
                aria-expanded={open}
                onClick={() => {
                    setLoaded(true);
                    setOpen(true);
                }}
                className={`fixed right-[calc(20px+env(safe-area-inset-right))] bottom-[calc(20px+env(safe-area-inset-bottom))] z-40 size-14 cursor-pointer items-center justify-center rounded-full bg-primary text-2xl text-white shadow-lg transition-colors hover:bg-(--primary-hover) focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-ink active:bg-(--primary-active) print:hidden ${open ? "hidden" : "flex"}`}
            >
                <MessageOutlined aria-hidden />
            </button>
            {loaded && (
                <AssistantPanel
                    open={open}
                    state={state}
                    onClose={close}
                    onAsk={question => request(question, { type: "ask", question })}
                    onRetry={() => request(state.lastQuestion, { type: "retry" })}
                    onConfirmAction={confirmAction}
                    onCancelAction={(messageId, index) =>
                        dispatch({ type: "action", messageId, index, change: { status: "cancelled" } })}
                />
            )}
        </>
    );
}
