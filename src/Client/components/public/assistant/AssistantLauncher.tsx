"use client";

import React, { useEffect, useReducer, useRef, useState } from "react";
import dynamic from "next/dynamic";
import { usePathname } from "next/navigation";
import { MessageOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { AUTH_CHANGED_EVENT, tokenStorage } from "@/libs/api";
import {
    chatReducer,
    errorKeyFor,
    historyFor,
    initialChatState,
    isAssistantPath,
    type ChatAction,
} from "@/libs/assistantChat";
import { askAssistant, useAssistantStatus } from "@/services/assistantService";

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

    useEffect(() => {
        // The next person on this device must not see answers fetched with the previous account.
        let signedIn = Boolean(tokenStorage.getAccessToken());
        const onSessionChange = () => {
            const stillSignedIn = Boolean(tokenStorage.getAccessToken());
            if (signedIn && !stillSignedIn) {
                requestRef.current?.abort();
                requestRef.current = null;
                dispatch({ type: "reset" });
            }
            signedIn = stillSignedIn;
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
                />
            )}
        </>
    );
}
