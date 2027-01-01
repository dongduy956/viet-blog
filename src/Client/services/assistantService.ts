import { ApiError, privateApi, usePublicApi } from "@/libs/api";

export interface AssistantReference {
    title: string;
    url: string;
    detail: string;
}

export interface AssistantAnswerPart {
    text?: string;
    /** The text sent so far came before a tool call; this part starts the real answer. */
    restart?: boolean;
    references?: AssistantReference[];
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
