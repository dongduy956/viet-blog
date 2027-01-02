export type InlineStyle = "strong" | "em" | "del" | "u" | "sub" | "sup";

export type Inline =
    | { type: "text" | "code"; text: string }
    | { type: InlineStyle; children: Inline[] }
    | { type: "link"; href: string; title?: string; children: Inline[] }
    | { type: "image"; src: string; alt: string; title?: string };

// Anything else, such as javascript:, stays plain text.
const SAFE_LINK = /^(?:https?:\/\/|mailto:|tel:|\/|#)/i;
const SAFE_IMAGE = /^(?:https?:\/\/|\/|data:image\/(?:png|jpe?g|gif|webp);base64,)/i;

const WORD = /[\p{L}\p{N}_]/u;
const SPACE = /\s/;

/** The parts of one line of Markdown: code, text styles, links and images. */
export function parseInline(text: string, links = true): Inline[] {
    const parts: Inline[] = [];
    const token = /`[^`]+`|!?\[|<u>|\*{1,3}|_{1,3}|~{1,2}|\^/g;
    let end = 0;
    const plain = (to: number) => {
        if (to > end) parts.push({ type: "text", text: text.slice(end, to) });
    };
    for (let match = token.exec(text); match; match = token.exec(text)) {
        const found = match[0];
        let part: Inline | undefined;
        let next = token.lastIndex;
        if (found.startsWith("`")) part = { type: "code", text: found.slice(1, -1) };
        else if (!found.endsWith("[")) {
            const close = found === "<u>" ? text.indexOf("</u>", next) : closingMark(text, match.index, found);
            if (close > next) {
                const children = parseInline(text.slice(next, close), links);
                part = found.length === 3 && found !== "<u>"
                    ? { type: "strong", children: [{ type: "em", children }] }
                    : { type: STYLES[found], children };
                next = close + (found === "<u>" ? 4 : found.length);
            }
        } else {
            const isImage = found.startsWith("!");
            const target = isImage || links ? readTarget(text, next) : undefined;
            if (target && isImage && SAFE_IMAGE.test(target.url))
                part = { type: "image", src: target.url, alt: target.label, title: target.title };
            else if (target && !isImage && SAFE_LINK.test(target.url))
                part = { type: "link", href: target.url, title: target.title, children: parseInline(target.label, false) };
            if (target && part) next = target.end;
        }
        if (!part) {
            // `***` may still open a shorter mark.
            if (/^[*_~]{2,}$/.test(found)) token.lastIndex = match.index + 1;
            continue;
        }
        plain(match.index);
        parts.push(part);
        end = token.lastIndex = next;
    }
    plain(text.length);
    return parts;
}

/** What a reader sees of it, for headings and descriptions. */
export function inlineText(parts: Inline[]): string {
    return parts.map(part => part.type === "image" ? part.alt : "children" in part ? inlineText(part.children) : part.text).join("");
}

const STYLES: Record<string, InlineStyle> = {
    "*": "em", "_": "em", "**": "strong", "__": "strong", "~~": "del", "~": "sub", "^": "sup", "<u>": "u",
};

/** Where the mark that opens at `start` closes, or -1 when it is only a sign, as in `2 * 3`. */
function closingMark(text: string, start: number, mark: string) {
    const sign = mark[0];
    const from = start + mark.length;
    if (from >= text.length || SPACE.test(text[from])) return -1;
    // snake_case is a name, not italic text.
    if (sign === "_" && WORD.test(text[start - 1] ?? "")) return -1;
    if (mark === "~" || mark === "^") {
        const close = text.indexOf(mark, from);
        return close > from && !SPACE.test(text.slice(from, close)) ? close : -1;
    }
    for (let at = text.indexOf(mark, from); at >= 0;) {
        let end = at;
        while (text[end] === sign) end++;
        // Three signs also close a style that is inside another one.
        const closes = at > from && !SPACE.test(text[at - 1]) && (end - at === mark.length || end - at === 3) &&
            (sign !== "_" || !WORD.test(text[end] ?? ""));
        if (closes) return end - mark.length;
        at = text.indexOf(mark, end);
    }
    return -1;
}

// Reads `label](url "title")`. Brackets may be nested in the label and in the URL.
function readTarget(text: string, start: number) {
    const close = closing(text, start, /[[\]]/g, "[");
    if (close < 0 || text[close + 1] !== "(") return;
    let from = close + 2;
    while (text[from] === " ") from++;
    const inAngles = text[from] === "<";
    const to = inAngles ? text.indexOf(">", ++from) : closing(text, from, /[()\s]/g, "(");
    if (to <= from) return;
    const rest = /(?:\s+(?:"([^"]*)"|'([^']*)'))?\s*\)/y;
    rest.lastIndex = inAngles ? to + 1 : to;
    const tail = rest.exec(text);
    if (!tail) return;
    return { label: text.slice(start, close), url: text.slice(from, to), title: tail[1] ?? tail[2], end: rest.lastIndex };
}

/** Where the bracket that is already open ends, or where a space ends the text before that. */
function closing(text: string, start: number, marks: RegExp, opening: string) {
    let depth = 0;
    marks.lastIndex = start;
    for (let mark = marks.exec(text); mark; mark = marks.exec(text)) {
        if (mark[0] === opening) depth++;
        else if (!mark[0].trim() || depth-- === 0) return mark.index;
    }
    return -1;
}
