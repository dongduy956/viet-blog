import { afterEach, describe, expect, test } from "bun:test";
import { ApiError } from "../../src/Client/libs/api/base";
import {
    chatReducer,
    errorKeyFor,
    historyFor,
    initialChatState,
    isAssistantPath,
    isInternalUrl,
    nextLength,
    shouldSubmit,
    visibleText,
    type ChatMessage,
} from "../../src/Client/libs/assistantChat";
import { askAssistant, type AssistantAnswerPart } from "../../src/Client/services/assistantService";

const enter = { key: "Enter", shiftKey: false, isComposing: false, keyCode: 13, repeat: false };
const reference = { title: "Top", url: "/posts/top", detail: "3 lượt xem" };

describe("assistant chat", () => {
    test("shows only on reader pages", () => {
        for (const path of ["/", "/posts/a", "/administrators", "/ca-nhan"]) expect(isAssistantPath(path)).toBe(true);
        for (const path of ["/admin", "/admin/posts", "/login", "/register", "/forgot-password", "/reset-password"])
            expect(isAssistantPath(path)).toBe(false);
    });

    test("Enter sends, but not while an input method is composing Vietnamese text", () => {
        expect(shouldSubmit(enter)).toBe(true);
        expect(shouldSubmit({ ...enter, shiftKey: true })).toBe(false);
        expect(shouldSubmit({ ...enter, isComposing: true })).toBe(false);
        expect(shouldSubmit({ ...enter, keyCode: 229 })).toBe(false);
        expect(shouldSubmit({ ...enter, repeat: true })).toBe(false);
        expect(shouldSubmit({ ...enter, key: "a" })).toBe(false);
    });

    test("a second question is ignored while the first is pending", () => {
        const asked = chatReducer(initialChatState, { type: "ask", question: "Bài nào hot?" });
        expect(asked.pending).toBe(true);
        expect(asked.messages.map(message => message.text)).toEqual(["Bài nào hot?"]);
        expect(chatReducer(asked, { type: "ask", question: "Bài nào hot?" })).toBe(asked);
    });

    test("an answer keeps its references and clears the pending state", () => {
        const asked = chatReducer(initialChatState, { type: "ask", question: "Bài nào hot?" });
        const answered = [{ text: "To" }, { text: "p" }, { done: true, references: [reference] }]
            .reduce((state, part) => chatReducer(state, { type: "part", part }), asked);
        expect(answered.pending).toBe(false);
        expect(answered.messages[1]).toMatchObject({ role: "assistant", text: "Top", references: [reference] });
        expect(new Set(answered.messages.map(message => message.id)).size).toBe(2);
    });

    test("text shows up while the answer is still being written", () => {
        const asked = chatReducer(initialChatState, { type: "ask", question: "?" });
        const writing = chatReducer(asked, { type: "part", part: { text: "Bài " } });
        expect(writing).toMatchObject({ pending: true, messages: [{ role: "user" }, { role: "assistant", text: "Bài " }] });
        const more = chatReducer(writing, { type: "part", part: { text: "hot" } });
        expect(more.messages).toHaveLength(2);
        expect(more.messages[1]).toMatchObject({ id: writing.messages[1].id, text: "Bài hot" });
    });

    test("a restart replaces the text written before a tool call with a new message", () => {
        const asked = chatReducer(initialChatState, { type: "ask", question: "?" });
        const waiting = chatReducer(asked, { type: "part", part: { text: "Để tôi tìm" } });
        const restarted = chatReducer(waiting, { type: "part", part: { text: "Bài hot", restart: true } });
        expect(restarted.messages.map(message => message.text)).toEqual(["?", "Bài hot"]);
        expect(restarted.messages[1].id).not.toBe(waiting.messages[1].id);
    });

    test("a failure keeps the text already shown until the question is retried", () => {
        const asked = chatReducer(initialChatState, { type: "ask", question: "?" });
        const writing = chatReducer(asked, { type: "part", part: { text: "Bài" } });
        const failed = chatReducer(writing, { type: "fail", error: "errorQuota" });
        expect(failed).toMatchObject({ pending: false, error: "errorQuota" });
        expect(failed.messages[1]).toMatchObject({ text: "Bài", incomplete: true });
        expect(historyFor(failed.messages)).toEqual([]);
        expect(chatReducer(failed, { type: "retry" }).messages.map(message => message.text)).toEqual(["?"]);
    });

    test("references with unsafe links are dropped", () => {
        const asked = chatReducer(initialChatState, { type: "ask", question: "?" });
        const answered = chatReducer(asked, {
            type: "part",
            part: { text: "x", done: true, references: [{ ...reference, url: "https://evil.example" }, reference] },
        });
        expect(answered.messages[1].references).toEqual([reference]);
    });

    test("retry repeats the failed question without duplicating it", () => {
        const asked = chatReducer(initialChatState, { type: "ask", question: "Bài nào hot?" });
        const failed = chatReducer(asked, { type: "fail", error: "errorRate" });
        expect(failed).toMatchObject({ pending: false, error: "errorRate", lastQuestion: "Bài nào hot?" });
        const retried = chatReducer(failed, { type: "retry" });
        expect(retried).toMatchObject({ pending: true, error: null });
        expect(retried.messages).toHaveLength(1);
        expect(chatReducer(retried, { type: "retry" })).toBe(retried);
    });

    test("reset clears the conversation and ignores an answer that arrives late", () => {
        const asked = chatReducer(initialChatState, { type: "ask", question: "Bài nào hot?" });
        const reset = chatReducer(asked, { type: "reset" });
        expect(reset).toEqual(initialChatState);
        expect(chatReducer(reset, { type: "part", part: { text: "Top" } })).toBe(reset);
        expect(chatReducer(reset, { type: "fail", error: "errorRate" })).toBe(reset);
    });

    test("history holds the last six earlier turns as plain text", () => {
        const messages: ChatMessage[] = Array.from({ length: 9 }, (_, index) => ({
            id: index + 1,
            role: index % 2 === 0 ? "user" : "assistant",
            text: `turn ${index + 1}`,
            references: [reference],
        }));
        expect(historyFor(messages)).toEqual([3, 4, 5, 6, 7, 8].map(turn => ({
            role: turn % 2 === 1 ? "user" : "assistant",
            text: `turn ${turn}`,
        })));
    });

    test("history skips questions that never got an answer", () => {
        const messages: ChatMessage[] = [
            { id: 1, role: "user", text: "failed" },
            { id: 2, role: "user", text: "asked" },
            { id: 3, role: "assistant", text: "answered" },
            { id: 4, role: "user", text: "current" },
        ];
        expect(historyFor(messages)).toEqual([
            { role: "user", text: "asked" },
            { role: "assistant", text: "answered" },
        ]);
    });

    test("errors map to messages people can act on", () => {
        const failure = (status: number) => new ApiError("x", status, { data: null, hasError: true, errors: [] } as never);
        expect(errorKeyFor(failure(429))).toBe("errorRate");
        expect(errorKeyFor(failure(402))).toBe("errorQuota");
        expect(errorKeyFor(failure(502))).toBe("errorUnavailable");
        expect(errorKeyFor(failure(503))).toBe("errorUnavailable");
        expect(errorKeyFor(new TypeError("network"))).toBe("errorUnavailable");
    });

    test("text is revealed by whole words, and faster when more is waiting", () => {
        expect(visibleText("Bài viết hot", 0)).toBe("Bài");
        expect(visibleText("Bài viết hot", 5)).toBe("Bài viết");
        expect(visibleText("Bài viết hot", 12)).toBe("Bài viết hot");
        expect(nextLength(0, 1000, 100)).toBeGreaterThan(nextLength(0, 20, 100));
        expect(nextLength(19, 20, 100)).toBe(20);
    });

    test("only links inside the site are accepted", () => {
        expect(isInternalUrl("/posts/a")).toBe(true);
        for (const url of ["//x", "/\\x", "https://x", "javascript:x", "/", ""]) expect(isInternalUrl(url)).toBe(false);
    });
});

describe("reading a streamed answer", () => {
    const originalFetch = globalThis.fetch;
    afterEach(() => {
        globalThis.fetch = originalFetch;
    });

    const ask = async (chunks: Uint8Array[], init?: ResponseInit) => {
        globalThis.fetch = (async () => new Response(new ReadableStream({
            start(controller) {
                chunks.forEach(chunk => controller.enqueue(chunk));
                controller.close();
            },
        }), init)) as unknown as typeof fetch;
        const parts: AssistantAnswerPart[] = [];
        const error = await askAssistant(
            { message: "?", locale: "vi", history: [] },
            new AbortController().signal,
            part => parts.push(part),
        ).then(() => null, reason => reason);
        return { parts, error };
    };
    const bytes = (text: string) => new TextEncoder().encode(text);

    test("lines and Vietnamese letters may be split anywhere between network chunks", async () => {
        const body = bytes('{"text":"Bài "}\n{"text":"nổi bật"}\n{"done":true,"references":[]}\n');
        const { parts, error } = await ask(Array.from(body, byte => Uint8Array.of(byte)));
        expect(error).toBeNull();
        expect(parts).toEqual([{ text: "Bài " }, { text: "nổi bật" }, { done: true, references: [] }]);
    });

    test("a failure line after some text reports its status", async () => {
        const { parts, error } = await ask([bytes('{"text":"Bài"}\n{"hasError":true,"statusCode":402,"errors":["quota"]}\n')]);
        expect(parts).toEqual([{ text: "Bài" }]);
        expect(errorKeyFor(error)).toBe("errorQuota");
    });

    test("a failure before any text keeps its HTTP status", async () => {
        const { error } = await ask([bytes('{"data":null,"hasError":true,"errors":["slow down"]}')],
            { status: 429, headers: { "content-type": "application/json" } });
        expect(errorKeyFor(error)).toBe("errorRate");
    });

    test("an answer that stops without its last line is a failure", async () => {
        const { parts, error } = await ask([bytes('{"text":"Bài"}\n')]);
        expect(parts).toHaveLength(1);
        expect(errorKeyFor(error)).toBe("errorUnavailable");
        expect(error).toBeInstanceOf(Error);
    });
});
