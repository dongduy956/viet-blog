import { publicApi } from "@/libs/api";

export type ShareTarget = { postId: number } | { authorId: number };

const TIMEOUT_MS = 3_000;

/** Short address of a page. Resolves to the long one when there is no short link, so sharing never fails. */
export async function shareUrl(target: ShareTarget, longUrl: string): Promise<string> {
    try {
        const { data } = await publicApi.post<{ code?: string }>("/api/short-links/share", target, {
            signal: AbortSignal.timeout(TIMEOUT_MS),
        });
        return data?.code ? `${window.location.origin}/s/${data.code}` : longUrl;
    } catch {
        return longUrl;
    }
}

/** Copies text that is still being loaded. */
export async function copyText(text: Promise<string>): Promise<void> {
    if (typeof ClipboardItem !== "undefined" && typeof navigator.clipboard?.write === "function") {
        try {
            // Safari only allows copying during the click, so the clipboard has to wait for the text itself.
            const blob = text.then((value) => new Blob([value], { type: "text/plain" }));
            await navigator.clipboard.write([new ClipboardItem({ "text/plain": blob })]);
            return;
        } catch {
            // Some browsers do not accept text that is still loading.
        }
    }
    await navigator.clipboard.writeText(await text);
}
