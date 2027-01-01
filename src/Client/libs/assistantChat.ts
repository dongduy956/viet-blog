import { ACTION_BITS, hasPermission, parseAdminAccessToken } from "@/app/admin/_layout/permissions";
import { ApiError } from "@/libs/api/base";
import type { AssistantAction, AssistantActionResult, AssistantAnswerPart, AssistantReference } from "@/services/assistantService";

const MAX_HISTORY_TURNS = 6;
const PAGES_WITHOUT_ASSISTANT = [
    "/admin/login", "/admin/register", "/admin/forgot-password",
    "/login", "/register", "/forgot-password", "/reset-password",
];

const STAFF_SUGGESTIONS = [
    { key: "suggestReport", module: "posts" },
    { key: "suggestPending", module: "comments" },
    { key: "suggestNewUsers", module: "users" },
] as const;

export type ChatErrorKey = "errorRate" | "errorQuota" | "errorUnavailable";

export type ActionStatus = "waiting" | "running" | "done" | "partial" | "cancelled" | "failed" | "unclear";

/** A change that waits for the person, and what became of it. */
export type ActionCard = AssistantAction & {
    status: ActionStatus;
    result?: AssistantActionResult;
    /** Why it was not done, or is not known to be done. */
    problem?: string;
};

const ACTION_NOTES: Record<ActionStatus, string> = {
    waiting: "waiting for confirmation",
    running: "in progress",
    done: "done",
    partial: "partly done",
    cancelled: "cancelled",
    failed: "failed",
    unclear: "outcome unknown",
};

export type ChatMessage = {
    id: number;
    role: "user" | "assistant";
    text: string;
    references?: AssistantReference[];
    actions?: ActionCard[];
    /** The connection or the AI failed before the answer was finished. */
    incomplete?: boolean;
};

export type ChatState = {
    messages: ChatMessage[];
    pending: boolean;
    error: ChatErrorKey | null;
    lastQuestion: string;
};

export type ChatAction =
    | { type: "ask"; question: string }
    | { type: "part"; part: AssistantAnswerPart }
    | { type: "fail"; error: ChatErrorKey }
    | { type: "action"; messageId: number; index: number; change: Pick<ActionCard, "status" | "result" | "problem"> }
    | { type: "retry" }
    | { type: "reset" };

export const initialChatState: ChatState = { messages: [], pending: false, error: null, lastQuestion: "" };

export function chatReducer(state: ChatState, action: ChatAction): ChatState {
    const last = state.messages.at(-1);
    const nextId = (last?.id ?? 0) + 1;
    switch (action.type) {
        case "ask":
            if (state.pending) return state;
            return {
                messages: [...state.messages, { id: nextId, role: "user", text: action.question }],
                pending: true,
                error: null,
                lastQuestion: action.question,
            };
        case "part": {
            if (!state.pending) return state;
            const { text = "", restart, references = [], actions = [], done } = action.part;
            const written = last?.role === "assistant" ? last : null;
            return {
                ...state,
                messages: [...(written ? state.messages.slice(0, -1) : state.messages), {
                    id: written && !restart ? written.id : nextId,
                    role: "assistant",
                    text: written && !restart ? written.text + text : text,
                    references: references.filter(reference => isInternalUrl(reference.url)),
                    actions: actions.map(prepared => ({ ...prepared, status: "waiting" as const })),
                }],
                pending: !done,
            };
        }
        case "fail":
            if (!state.pending) return state;
            return {
                ...state,
                messages: last?.role === "assistant"
                    ? [...state.messages.slice(0, -1), { ...last, incomplete: true }]
                    : state.messages,
                pending: false,
                error: action.error,
            };
        case "action":
            return {
                ...state,
                messages: state.messages.map(message => message.id !== action.messageId ? message : {
                    ...message,
                    actions: message.actions?.map((card, index) =>
                        index === action.index ? { ...card, problem: undefined, ...action.change } : card),
                }),
            };
        case "retry":
            if (state.pending || !state.error) return state;
            return {
                ...state,
                messages: last?.incomplete ? state.messages.slice(0, -1) : state.messages,
                pending: true,
                error: null,
            };
        case "reset":
            return initialChatState;
    }
}

export function isAssistantPath(pathname: string): boolean {
    return !PAGES_WITHOUT_ASSISTANT.some(page => pathname === page || pathname.startsWith(`${page}/`));
}

/** Whether a conversation may hold answers fetched for somebody other than the person now on the page. */
export function belongsToOther(askedBy: string | null, current: string | null): boolean {
    return askedBy !== null && askedBy !== current;
}

/** Example questions that the person on this page is allowed to have answered. */
export function suggestionsFor(pathname: string, token: string | null) {
    if (!token) return ["suggestPopular", "suggestLatest", "suggestHelp"] as const;
    if (!pathname.startsWith("/admin/") && pathname !== "/admin")
        return ["suggestPopular", "suggestHistory", "suggestHelp"] as const;
    const access = parseAdminAccessToken(token);
    return [
        ...STAFF_SUGGESTIONS.filter(({ module }) => hasPermission(access, module, ACTION_BITS.read)).map(({ key }) => key),
        "suggestAdminHelp" as const,
    ];
}

export function errorKeyFor(error: unknown): ChatErrorKey {
    if (error instanceof ApiError && error.status === 429) return "errorRate";
    if (error instanceof ApiError && error.status === 402) return "errorQuota";
    return "errorUnavailable";
}

/** The start of the text, up to the end of the word at the given length. */
export function visibleText(text: string, length: number): string {
    const restOfWord = text.slice(length).search(/\s/);
    return restOfWord < 0 ? text : text.slice(0, length + restOfWord);
}

/** The AI sends text in uneven blocks. This spreads them out, and catches up when many letters are waiting. */
export function nextLength(shown: number, total: number, elapsedMs: number): number {
    const lettersPerSecond = 80 + 2 * (total - shown);
    return Math.min(total, shown + lettersPerSecond * elapsedMs / 1000);
}

/** Earlier answered turns, oldest first. The question being asked is sent separately. */
export function historyFor(messages: ChatMessage[]): { role: string; text: string }[] {
    const isAnswer = (message?: ChatMessage) => message?.role === "assistant" && !message.incomplete;
    return messages
        .filter((message, index) => isAnswer(message) || (message.role === "user" && isAnswer(messages[index + 1])))
        .slice(-MAX_HISTORY_TURNS)
        .map(({ role, text, actions = [] }) => ({
            role,
            // The AI has to know what became of its cards, but never sees what a change returned.
            text: [text, ...actions.map(({ status, title }) => `[${ACTION_NOTES[status]}] ${title}`)].filter(Boolean).join("\n"),
        }));
}

export function shouldSubmit(event: {
    key: string;
    shiftKey: boolean;
    isComposing: boolean;
    keyCode: number;
    repeat: boolean;
}): boolean {
    // 229 is what browsers report while an input method (Telex, VNI) is still composing a word.
    return event.key === "Enter" && !event.shiftKey && !event.isComposing && event.keyCode !== 229 && !event.repeat;
}

export function isInternalUrl(url: string): boolean {
    return /^\/[^/\\]/.test(url);
}
