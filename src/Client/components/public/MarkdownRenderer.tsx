"use client";

import React, { createContext, useContext, useState } from "react";
import Link from "next/link";
import { articleHeadings, type ArticleHeading } from "@/libs/articleHeadings";
import { parseInline, type Inline } from "@/libs/markdownInline";
import { readList, type MarkdownList } from "@/libs/markdownList";
import { BorderOutlined, CheckOutlined, CheckSquareFilled, CopyOutlined } from "@ant-design/icons";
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
  const firstLevel = Math.min(...headings.map(heading => heading.level));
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
      const Heading = (["h2", "h3", "h4", "h5", "h6"] as const)[Math.min(depth, 4)];
      const size = depth === 0 ? "text-[1.55em]" : depth === 1 ? "text-[1.32em]" : depth === 2 ? "text-[1.14em]" : "text-[1em]";
      nodes.push(
        <Heading id={heading.id} key={heading.id} tabIndex={-1}
          className={`mt-9 mb-4 scroll-mt-28 font-bold leading-snug tracking-tight text-foreground ${size}`}>
          {renderInline(line.slice(heading.level + 1).trim())}
        </Heading>
      );
      i++;
      continue;
    }

    if (/^\s*([-*_])(?:\s*\1){2,}\s*$/.test(line)) {
      nodes.push(<hr key={`line-${i}`} className="my-9 border-(--border-subtle)" />);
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

    const found = readList(lines, i);
    if (found) {
      nodes.push(<ListBlock key={`list-${i}`} list={found.list} className="my-3.5" />);
      i = found.next;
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

function ListBlock({ list, className }: { list: MarkdownList; className: string }) {
  const { locale } = useLanguage();
  const items = list.items.map((item, index) => (
    <li key={index} className={item.done === undefined ? "" : "relative list-none"}>
      {item.done !== undefined && (
        <span className="absolute right-full mr-2 text-primary-ink">
          {item.done ? <CheckSquareFilled aria-hidden /> : <BorderOutlined aria-hidden />}
          <span className="sr-only">{locale === "en" ? item.done ? "Done: " : "To do: " : item.done ? "Đã xong: " : "Chưa xong: "}</span>
        </span>
      )}
      {item.lines.map((line, row) => (
        <React.Fragment key={row}>{row > 0 && <br />}{renderInline(line)}</React.Fragment>
      ))}
      {item.lists.map((inner, row) => <ListBlock key={row} list={inner} className="mt-1.5" />)}
    </li>
  ));
  const classes = `space-y-1.5 marker:text-[#235c52] dark:marker:text-[#34d399] break-words ${className}`;
  if (!list.ordered) return <ul className={`list-disc pl-6 sm:pl-7 ${classes}`}>{items}</ul>;
  // Long numbers need more room in front of the text.
  const digits = String(list.start + list.items.length - 1).length;
  return (
    <ol start={list.start} className={`list-decimal marker:font-semibold ${classes}`} style={{ paddingInlineStart: `calc(${digits}ch + 1.1em)` }}>
      {items}
    </ol>
  );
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

const renderInline = (text: string) => <InlineParts parts={parseInline(text)} />;

function InlineParts({ parts }: { parts: Inline[] }): React.ReactNode {
  return parts.map((part, index) => {
    switch (part.type) {
      case "code":
        return (
          <code
            key={index}
            className="px-1.5 py-0.5 rounded-md bg-slate-100 dark:bg-slate-800 text-[#235c52] dark:text-[#34d399] font-mono text-xs border border-slate-200/80 dark:border-slate-700 break-all"
          >
            {part.text}
          </code>
        );
      case "strong":
        return <strong key={index} className="font-bold text-slate-900 dark:text-slate-100"><InlineParts parts={part.children} /></strong>;
      case "em":
      case "del":
      case "u":
      case "sub":
      case "sup":
        return <part.type key={index}><InlineParts parts={part.children} /></part.type>;
      case "link":
        return <ArticleLink key={index} href={part.href} title={part.title}><InlineParts parts={part.children} /></ArticleLink>;
      case "image":
        return <ArticleImage key={index} src={part.src} alt={part.alt} title={part.title} />;
      default:
        return part.text;
    }
  });
}

function ArticleImage({ src, alt, title }: { src: string; alt: string; title?: string }) {
  const cdn = isCdnImage(src);
  // The width of an image in Markdown is unknown, so each screen gets one size that is never enlarged.
  return (
    <picture>
      {cdn && <source media="(max-width: 640px)" srcSet={cdnImageLoader({ src, width: 1080 })} />}
      <img src={cdn ? cdnImageLoader({ src, width: 1600 }) : src} alt={alt} title={title} loading="lazy" decoding="async"
        className="mx-auto block h-auto max-w-full rounded-xl" />
    </picture>
  );
}

function ArticleLink({ href, title, children }: { href: string; title?: string; children: React.ReactNode }) {
  const { locale } = useLanguage();
  const inPreview = useContext(LinksInNewTab);
  const className = "rounded-sm font-medium text-primary-ink! underline! decoration-1 underline-offset-4 hover:decoration-2 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-ink";
  if (href.startsWith("#") || /^(?:mailto|tel):/i.test(href)) return <a href={href} title={title} className={className}>{children}</a>;
  if (/^\/(?![/\\])/.test(href) && !inPreview) return <Link href={href} title={title} className={className}>{children}</Link>;
  return (
    <a href={href} title={title} target="_blank" rel="noopener noreferrer" className={className}>
      {children}
      <span className="sr-only">{locale === "en" ? " (opens in a new tab)" : " (mở trong tab mới)"}</span>
    </a>
  );
}
