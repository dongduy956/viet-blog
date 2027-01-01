import { ApiError, privateApi, tokenStorage, usePublicApi } from "@/libs/api";
import { isTokenExpired } from "@/libs/jwt";

export interface AssistantReference {
    title: string;
    url: string;
    detail: string;
}

/** A change the assistant prepared. It only happens when the person confirms it. */
export interface AssistantAction {
    operation: string;
    /** Goes back to the server unchanged. */
    arguments: string;
    title: string;
    details?: string[];
    /** Cannot be undone, or reaches many people. */
    dangerous?: boolean;
}

export interface AssistantActionResult {
    message: string;
    /** Shown once, such as the first password of a new account. */
    secret?: string;
    /** Something was left unchanged because of an error; message says how much. */
    partial?: boolean;
    references?: AssistantReference[];
}

export interface AssistantAnswerPart {
    text?: string;
    /** The text sent so far came before a tool call; this part starts the real answer. */
    restart?: boolean;
    references?: AssistantReference[];
    actions?: AssistantAction[];
    done?: boolean;
}

interface AssistantFailure {
    hasError: true;
    statusCode: number;
    errors: string[];
}

export interface AssistantQuestion {
    message: string;
    locale: string;
    history: { role: string; text: string }[];
}

export function useAssistantStatus(enabled: boolean) {
    return usePublicApi<{ available: boolean }>(enabled && "/api/assistant/status", { errorRetryCount: 0 });
}

/** Reports each part of the answer while the AI writes it. Rejects when the answer could not be completed. */
export async function askAssistant(
    question: AssistantQuestion,
    signal: AbortSignal,
    onPart: (part: AssistantAnswerPart) => void,
): Promise<void> {
    // Guests may ask too, so an expired token is not refused: the person would silently be answered as a guest.
    const token = tokenStorage.getAccessToken();
    if (token && isTokenExpired(token)) await tokenStorage.refreshTokens();

    const { data: response } = await privateApi.download("/api/assistant/ask", question, { signal });
    const reader = response.body!.getReader();
    const decoder = new TextDecoder();
    let buffer = "";
    for (;;) {
        const { done, value } = await reader.read();
        if (done) throw new Error("The answer ended early.");
        buffer += decoder.decode(value, { stream: true });
        const lines = buffer.split("\n");
        buffer = lines.pop()!;
        for (const line of lines) {
            const part: AssistantAnswerPart | AssistantFailure = JSON.parse(line);
            if ("hasError" in part)
                throw new ApiError(part.errors.join("; "), part.statusCode, { ...part, data: null });
            onPart(part);
            if (part.done) return;
        }
    }
}

/** Carries out a change after the person confirmed it, with that person's own permissions. */
export async function runAssistantAction(action: AssistantAction, locale: string): Promise<AssistantActionResult> {
    const { data } = await privateApi.post<AssistantActionResult>("/api/assistant/actions", {
        operation: action.operation,
        arguments: action.arguments,
        locale,
    });
    return data;
}
