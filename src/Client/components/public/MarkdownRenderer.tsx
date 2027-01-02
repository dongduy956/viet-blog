"use client";

import React, { createContext, useContext, useState } from "react";
import Link from "next/link";
import { articleHeadings, type ArticleHeading } from "@/libs/articleHeadings";
import { CheckOutlined, CopyOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { cdnImageLoader, isCdnImage } from "@/libs/cdnImage";

interface MarkdownRendererProps {
  content: string;
  className?: string;
  headings?: ArticleHeading[];
  /** For previews, where following a link would leave unsaved work. */
  linksInNewTab?: boolean;
}

const LinksInNewTab = createContext(false);

export const MarkdownRenderer: React.FC<MarkdownRendererProps> = ({
  content,
  className = "",
  headings = articleHeadings(content),
  linksInNewTab = false,
}) => {
  const blocks = parseMarkdown(content, headings);

  return (
    <div className={`max-w-full leading-[1.8] wrap-anywhere text-slate-800 dark:text-slate-200 [&>:first-child]:mt-0 ${className}`}>
      <LinksInNewTab value={linksInNewTab}>
        {blocks.map((block, idx) => (
          <React.Fragment key={idx}>{block}</React.Fragment>
        ))}
      </LinksInNewTab>
    </div>
  );
};

function parseMarkdown(md: string, headings: ArticleHeading[]): React.ReactNode[] {
  if (!md) return [];
  const lines = md.split("\n");
  const byLine = new Map(headings.map(heading => [heading.line, heading]));
  const firstLevel = Math.min(3, ...headings.map(heading => heading.level));
  const nodes: React.ReactNode[] = [];
  let i = 0;

  while (i < lines.length) {
    const line = lines[i];

    // Code Block ```lang
    if (line.trim().startsWith("```")) {
      const lang = line.trim().replace(/^```/, "").trim() || "code";
      const codeLines: string[] = [];
      i++;
      while (i < lines.length && !lines[i].trim().startsWith("```")) {
        codeLines.push(lines[i]);
        i++;
      }
      i++; // skip closing ```
      const codeText = codeLines.join("\n");
      nodes.push(
        <CodeBlock key={`code-${i}`} code={codeText} language={lang} />
      );
      continue;
    }

    const heading = byLine.get(i);
    if (heading) {
      const depth = heading.level - firstLevel;
      const Heading = (["h2", "h3", "h4"] as const)[depth];
      const size = depth === 0 ? "text-[1.55em]" : depth === 1 ? "text-[1.32em]" : "text-[1.14em]";
      nodes.push(
        <Heading id={heading.id} key={heading.id} tabIndex={-1}
          className={`mt-9 mb-4 scroll-mt-28 font-bold leading-snug tracking-tight text-foreground ${size}`}>
          {renderInline(line.slice(heading.level + 1).trim())}
        </Heading>
      );
      i++;
      continue;
    }

    // Blockquote
    if (line.startsWith("> ")) {
      const quoteLines: string[] = [line.slice(2)];
      i++;
      while (i < lines.length && lines[i].startsWith("> ")) {
        quoteLines.push(lines[i].slice(2));
        i++;
      }
      nodes.push(
        <blockquote
          key={`quote-${i}`}
          className="border-l-4 border-[#235c52] dark:border-[#34d399] bg-[#eef5f3] dark:bg-[#235c52]/15 rounded-r-xl px-4 py-3 my-4 italic text-slate-700 dark:text-slate-300 break-words"
        >
          {quoteLines.map((ql, qIdx) => (
            <p key={qIdx} className="my-1">{renderInline(ql)}</p>
          ))}
        </blockquote>
      );
      continue;
    }

    // Markdown Table Check
    if (line.trim().startsWith("|") && line.trim().endsWith("|")) {
      const tableLines: string[] = [line.trim()];
      i++;
      while (i < lines.length && lines[i].trim().startsWith("|") && lines[i].trim().endsWith("|")) {
        tableLines.push(lines[i].trim());
        i++;
      }
      nodes.push(<MarkdownTable key={`table-${i}`} lines={tableLines} />);
      continue;
    }

    // Bullet List
    if (line.trim().startsWith("- ") || line.trim().startsWith("* ")) {
      const listItems: string[] = [line.trim().slice(2)];
      i++;
      while (
        i < lines.length &&
        (lines[i].trim().startsWith("- ") || lines[i].trim().startsWith("* "))
      ) {
        listItems.push(lines[i].trim().slice(2));
        i++;
      }
      nodes.push(
        <ul
          key={`list-${i}`}
          className="space-y-1.5 my-3.5 pl-5 sm:pl-6 list-disc marker:text-[#235c52] dark:marker:text-[#34d399] break-words"
        >
          {listItems.map((item, lIdx) => (
            <li key={lIdx}>{renderInline(item)}</li>
          ))}
        </ul>
      );
      continue;
    }

    // Empty line
    if (line.trim() === "") {
      i++;
      continue;
    }

    // Regular paragraph
    nodes.push(
      <p key={`p-${i}`} className="my-5 break-words">
        {renderInline(line)}
      </p>
    );
    i++;
  }

  return nodes;
}

function CodeBlock({ code, language }: { code: string; language: string }) {
  const { dict } = useLanguage();
  const [copied, setCopied] = useState(false);
  const [copyError, setCopyError] = useState(false);

  const handleCopy = async () => {
    setCopied(false);
    setCopyError(false);
    try {
      await navigator.clipboard.writeText(code);
      setCopied(true);
      setTimeout(() => setCopied(false), 2000);
    } catch {
      setCopyError(true);
    }
  };

  return (
    <div className="relative group my-5 rounded-2xl overflow-hidden border border-slate-800 dark:border-slate-800/80 bg-slate-950 text-slate-100 shadow-xl max-w-full">
      {/* Code Header bar */}
      <div className="flex items-center justify-between px-3 sm:px-4 py-2.5 bg-slate-900/90 border-b border-slate-800/80 text-xs font-mono text-slate-400">
        <div className="flex items-center gap-2">
          <div className="flex gap-1.5">
            <div className="w-2.5 h-2.5 rounded-full bg-rose-500/80"></div>
            <div className="w-2.5 h-2.5 rounded-full bg-amber-500/80"></div>
            <div className="w-2.5 h-2.5 rounded-full bg-emerald-500/80"></div>
          </div>
          <span className="uppercase tracking-wider font-semibold ml-2 text-slate-300 text-[11px] sm:text-xs">
            {language}
          </span>
        </div>
        <button
          onClick={handleCopy}
          className="flex min-h-11 cursor-pointer items-center gap-1.5 px-2.5 py-1 rounded-lg bg-slate-800 hover:bg-slate-700 text-slate-300 hover:text-white transition-all text-xs"
        >
          {copied ? (
            <>
              <CheckOutlined className="text-emerald-400" />
              <span className="text-emerald-400">{dict.common.copied}</span>
            </>
          ) : (
            <>
              <CopyOutlined />
              <span>{dict.common.copyCode}</span>
            </>
          )}
        </button>
      </div>
      {/* Code content - Horizontal Scroll */}
      {copyError && <p role="alert" className="px-3 sm:px-4 text-xs text-rose-400">{dict.common.errorOccurred}: {dict.common.copyCode}</p>}
      <pre className="p-3 sm:p-4.5 overflow-x-auto text-xs sm:text-sm font-mono leading-relaxed text-slate-200 max-w-full">
        <code>{code}</code>
      </pre>
    </div>
  );
}

function MarkdownTable({ lines }: { lines: string[] }) {
  if (lines.length < 2) return null;
  const headerCells = lines[0].split("|").filter((c, idx, arr) => idx > 0 && idx < arr.length - 1).map(c => c.trim());
  const bodyRows = lines.slice(2).map(row =>
    row.split("|").filter((c, idx, arr) => idx > 0 && idx < arr.length - 1).map(c => c.trim())
  );

  return (
    <div className="overflow-x-auto max-w-full my-5 rounded-xl border border-slate-200 dark:border-slate-800 shadow-xs">
      <table className="min-w-full divide-y divide-slate-200 dark:divide-slate-800 text-left text-xs sm:text-sm">
        <thead className="bg-slate-50 dark:bg-slate-800/80 font-bold text-slate-800 dark:text-slate-200">
          <tr>
            {headerCells.map((cell, idx) => (
              <th key={idx} className="px-3 sm:px-4 py-2.5 font-semibold">
                {renderInline(cell)}
              </th>
            ))}
          </tr>
        </thead>
        <tbody className="divide-y divide-slate-100 dark:divide-slate-800/60 bg-white dark:bg-[#111827]">
          {bodyRows.map((row, rIdx) => (
            <tr key={rIdx} className="hover:bg-slate-50/50 dark:hover:bg-slate-800/40">
              {row.map((cell, cIdx) => (
                <td key={cIdx} className="px-3 sm:px-4 py-2.5 text-slate-600 dark:text-slate-300 whitespace-nowrap sm:whitespace-normal">
                  {renderInline(cell)}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

const IMAGE_SOURCE = String.raw`!\[[^\]]*\]\((?:https?:\/\/|\/|data:image\/)[^)\s]*(?:\s+(?:"[^"]*"|'[^']*'))?\)`;
// An address may hold one pair of brackets, as in Wikipedia links. Other schemes, such as javascript:, stay as text.
const LINK_SOURCE = String.raw`\[(?:${IMAGE_SOURCE}|[^\[\]])+\]\((?:https?:\/\/|mailto:|tel:|\/|#)(?:[^()\s]|\([^()\s]*\))*(?:\s+(?:"[^"]*"|'[^']*'))?\)`;
const INLINE_SOURCE = String.raw`\x60[^\x60]+\x60|${IMAGE_SOURCE}|${LINK_SOURCE}|\*\*[^*]+\*\*|\*[^*]+\*`;
const LINK = /^\[(.+)\]\(((?:[^()\s]|\([^()\s]*\))+)(?:\s+(?:"[^"]*"|'[^']*'))?\)$/;
const IMAGE = /^!\[([^\]]*)\]\((\S+?)(?:\s+(?:"[^"]*"|'[^']*'))?\)$/;

function ArticleImage({ src, alt }: { src: string; alt: string }) {
  const cdn = isCdnImage(src);
  // The width of an image in Markdown is unknown, so each screen gets one size that is never enlarged.
  return (
    <picture>
      {cdn && <source media="(max-width: 640px)" srcSet={cdnImageLoader({ src, width: 1080 })} />}
      <img src={cdn ? cdnImageLoader({ src, width: 1600 }) : src} alt={alt} loading="lazy" decoding="async"
        className="mx-auto block h-auto max-w-full rounded-xl" />
    </picture>
  );
}

function ArticleLink({ href, children }: { href: string; children: React.ReactNode }) {
  const { locale } = useLanguage();
  const linksInNewTab = useContext(LinksInNewTab);
  const className = "font-medium text-primary-ink! underline! underline-offset-4 decoration-1 hover:decoration-2";
  const internal = /^\/(?![/\\])/.test(href);
  const newTab = /^(https?:|\/[/\\])/i.test(href) || (internal && linksInNewTab);
  if (!newTab) return internal
    ? <Link href={href} className={className}>{children}</Link>
    : <a href={href} className={className}>{children}</a>;
  return (
    <a href={href} target="_blank" rel="noopener noreferrer" className={className}>
      {children}<span className="sr-only"> ({locale === "vi" ? "mở trong tab mới" : "opens in a new tab"})</span>
    </a>
  );
}

// Basic inline markdown renderer (images, links, bold, code)
function renderInline(text: string): React.ReactNode {
  const parts: React.ReactNode[] = [];
  const regex = new RegExp(INLINE_SOURCE, "g");
  let lastIdx = 0;
  let match: RegExpExecArray | null;

  while ((match = regex.exec(text)) !== null) {
    if (match.index > lastIdx) {
      parts.push(text.slice(lastIdx, match.index));
    }
    const token = match[0];
    const image = IMAGE.exec(token);
    const link = LINK.exec(token);
    if (image) {
      parts.push(<ArticleImage key={match.index} alt={image[1]} src={image[2]} />);
    } else if (link) {
      parts.push(<ArticleLink key={match.index} href={link[2]}>{renderInline(link[1])}</ArticleLink>);
    } else if (token.startsWith("`") && token.endsWith("`")) {
      parts.push(
        <code
          key={match.index}
          className="px-1.5 py-0.5 rounded-md bg-slate-100 dark:bg-slate-800 text-[#235c52] dark:text-[#34d399] font-mono text-xs border border-slate-200/80 dark:border-slate-700 break-all"
        >
          {token.slice(1, -1)}
        </code>
      );
    } else if (token.startsWith("**") && token.endsWith("**")) {
      parts.push(
        <strong key={match.index} className="font-bold text-slate-900 dark:text-slate-100">
          {renderInline(token.slice(2, -2))}
        </strong>
      );
    } else if (token.startsWith("*") && token.endsWith("*")) {
      parts.push(<em key={match.index}>{renderInline(token.slice(1, -1))}</em>);
    }
    lastIdx = regex.lastIndex;
  }

  if (lastIdx < text.length) {
    parts.push(text.slice(lastIdx));
  }

  return parts.length > 0 ? parts : text;
}
