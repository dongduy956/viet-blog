import { inlineText, parseInline } from "./markdownInline";

export interface ArticleHeading {
  line: number;
  id: string;
  label: string;
  level: number;
}

export function slugifyHeading(text: string) {
  return text.toLowerCase().normalize("NFD")
    .replace(/[\u0300-\u036f]/g, "").replace(/đ/g, "d")
    .replace(/[^a-z0-9\s-]/g, "").trim().replace(/\s+/g, "-");
}

/** The three upper levels that a post uses. Deeper ones would only make the outline long. */
export function outlineHeadings(headings: ArticleHeading[]) {
  const first = Math.min(...headings.map(heading => heading.level));
  return headings.filter(heading => heading.level < first + 3);
}

export function articleHeadings(content: string): ArticleHeading[] {
  const headings: ArticleHeading[] = [];
  const used = new Set(["article-content", "comments", "article-top", "article-outline", "discussion-title"]);
  let inCode = false;
  content.split("\n").forEach((line, index) => {
    if (line.trim().startsWith("```")) {
      inCode = !inCode;
      return;
    }
    if (inCode) return;
    const match = /^(#{1,6}) +(.+)/.exec(line);
    if (!match) return;
    const label = inlineText(parseInline(match[2])).replace(/[*\x60]/g, "").trim();
    if (!label) return;
    const base = slugifyHeading(label) || "section";
    let id = base;
    for (let suffix = 2; used.has(id); suffix++) id = `${base}-${suffix}`;
    used.add(id);
    headings.push({ line: index, id, label, level: match[1].length });
  });
  return headings;
}
