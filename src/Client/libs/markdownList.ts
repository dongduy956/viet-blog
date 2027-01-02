export interface MarkdownList {
    ordered: boolean;
    /** The number of the first item. */
    start: number;
    items: MarkdownListItem[];
}

export interface MarkdownListItem {
    lines: string[];
    /** Only for tasks. */
    done?: boolean;
    lists: MarkdownList[];
}

const ITEM = /^(\s*)(?:[-*+]|(\d{1,9})[.)])\s+(.*)$/;
const TASK = /^\[([ xX])\]\s+(.*)$/;

/** Reads the list that starts at a line, with the lists inside it. `next` is the first line after it. */
export function readList(lines: string[], from: number): { list: MarkdownList; next: number } | undefined {
    const first = readItem(lines[from]);
    if (!first) return;
    const list: MarkdownList = { ordered: first.ordered, start: first.number, items: [] };
    // The open lists, from the outside in.
    const open = [{ indent: first.indent, list }];
    let at = from;
    for (let index = from; index < lines.length; index++) {
        const line = lines[index];
        // An empty line belongs to the list when another item follows.
        if (!line.trim()) continue;
        const item = index === from ? first : readItem(line);
        let level = open[open.length - 1];
        if (!item) {
            const continues = index === at && indentOf(line) >= level.indent + 2 && !line.trim().startsWith("```");
            if (!continues) break;
            level.list.items[level.list.items.length - 1].lines.push(line.trim());
        } else {
            while (open.length > 1 && item.indent < level.indent) {
                open.pop();
                level = open[open.length - 1];
            }
            const inner = level.list.items.length > 0 && item.indent >= level.indent + 2;
            if (inner || item.ordered !== level.list.ordered) {
                if (!inner && open.length === 1) break;
                if (!inner) open.pop();
                const parent = open[open.length - 1].list.items;
                const child: MarkdownList = { ordered: item.ordered, start: item.number, items: [] };
                parent[parent.length - 1].lists.push(child);
                open.push({ indent: item.indent, list: child });
            }
            open[open.length - 1].list.items.push({ lines: [item.text], done: item.done, lists: [] });
        }
        at = index + 1;
    }
    return { list, next: at };
}

function readItem(line: string) {
    const match = ITEM.exec(line);
    if (!match) return;
    const task = TASK.exec(match[3]);
    return {
        indent: indentOf(line),
        ordered: match[2] !== undefined,
        number: Number(match[2] ?? 1),
        text: (task ? task[2] : match[3]).trim(),
        done: task ? task[1] !== " " : undefined,
    };
}

const indentOf = (line: string) => /^\s*/.exec(line)![0].replace(/\t/g, "    ").length;
