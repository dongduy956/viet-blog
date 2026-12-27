"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import { Button, Tooltip } from "antd";
import {
  CodeOutlined,
  CompressOutlined,
  ExpandOutlined,
} from "@ant-design/icons";
import { liquid } from "@codemirror/lang-liquid";
import CodeMirror, { type ReactCodeMirrorRef } from "@uiw/react-codemirror";
import { EditorView } from "@codemirror/view";
import { useLanguage } from "@/contexts/LanguageContext";
import { LiquidVariableMenu } from "./broadcast/LiquidVariableMenu";

interface LiquidHtmlEditorProps {
  value?: string;
  onChange?: (value: string) => void;
  disabled?: boolean;
}

export function LiquidHtmlEditor({
  value = "",
  onChange,
  disabled = false,
}: LiquidHtmlEditorProps) {
  const { locale, dict } = useLanguage();
  const t = dict.broadcastCompose;
  const editorRef = useRef<ReactCodeMirrorRef>(null);
  const [editorTheme, setEditorTheme] = useState<"light" | "dark">("light");
  const [isExpanded, setIsExpanded] = useState(false);

  const extensions = useMemo(() => {
    const isDark = editorTheme === "dark";

    return [
      EditorView.theme(
        {
          "&": {
            backgroundColor: isDark ? "#131922" : "#ffffff",
          },
          ".cm-gutters": {
            color: isDark ? "#94a3b8" : "#475569",
            backgroundColor: isDark ? "#18202b" : "#f4f6f5",
            borderRight: isDark ? "1px solid #1e2836" : "1px solid #e6e9e7",
          },
          ".cm-gutterElement": { color: isDark ? "#94a3b8" : "#475569" },
          ".cm-activeLineGutter": {
            color: isDark ? "#f8fafc" : "#0f172a",
            backgroundColor: isDark ? "#1e2836" : "#e6e9e7",
          },
        },
        { dark: isDark },
      ),
      liquid({
        variables: [
          {
            label: "recipient",
            type: "variable",
            detail: locale === "en" ? "Current recipient" : "Người nhận hiện tại",
          },
          {
            label: "broadcast",
            type: "variable",
            detail: locale === "en" ? "Broadcast metadata" : "Thông tin broadcast",
          },
        ],
        properties: (path) => {
          if (path.join(".") === "recipient") {
            return [
              { label: "email", type: "property" },
              { label: "address", type: "property" },
              { label: "displayName", type: "property" },
              { label: "id", type: "property" },
            ];
          }
          if (path.join(".") === "broadcast") {
            return [
              { label: "channel", type: "property" },
              { label: "subject", type: "property" },
              { label: "createdAtUtc", type: "property" },
            ];
          }
          return [];
        },
      }),
    ];
  }, [editorTheme, locale]);

  useEffect(() => {
    const root = document.documentElement;
    const updateTheme = () => {
      setEditorTheme(root.classList.contains("dark") ? "dark" : "light");
    };
    updateTheme();
    const observer = new MutationObserver(updateTheme);
    observer.observe(root, { attributes: true, attributeFilter: ["class"] });
    return () => observer.disconnect();
  }, []);

  const insertSnippet = (snippet: string) => {
    const view = editorRef.current?.view;
    if (!view || disabled) return;

    const selection = view.state.selection.main;
    view.dispatch({
      changes: { from: selection.from, to: selection.to, insert: snippet },
      selection: { anchor: selection.from + snippet.length },
      scrollIntoView: true,
    });
    view.focus();
  };

  const lineCount = useMemo(() => {
    if (!value) return 1;
    return value.split("\n").length;
  }, [value]);

  return (
    <div className="overflow-hidden rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-card)]">
      {/* Compact Editor Toolbar */}
      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-[var(--border-subtle)] bg-[var(--surface-muted)] px-3 py-2">
        <div className="flex items-center gap-2.5">
          <span className="inline-flex items-center gap-1.5 text-xs font-semibold text-[var(--foreground)]">
            <CodeOutlined className="text-[#235c52] dark:text-[#34d399]" />
            <span>{t.liquidEditorTitle}</span>
          </span>
          <LiquidVariableMenu
            onInsert={insertSnippet}
            disabled={disabled}
            size="small"
          />
        </div>

        <div className="flex items-center gap-3">
          <div className="flex items-center gap-1.5 text-xs text-[var(--text-secondary)]">
            <span className="tabular-nums">{lineCount}</span>
            <span>{t.liquidEditorLines}</span>
            <span>·</span>
            <span className="tabular-nums">
              {value.length.toLocaleString(locale === "en" ? "en-US" : "vi-VN")}
            </span>
            <span>{t.liquidEditorChars}</span>
          </div>

          <Tooltip
            title={isExpanded ? t.liquidEditorCollapse : t.liquidEditorExpand}
          >
            <Button
              type="text"
              size="small"
              icon={isExpanded ? <CompressOutlined /> : <ExpandOutlined />}
              onClick={() => setIsExpanded((prev) => !prev)}
              aria-label={
                isExpanded ? t.liquidEditorCollapse : t.liquidEditorExpand
              }
              className="!min-h-[36px] !min-w-[36px] !h-9 !w-9 !rounded-lg !text-[var(--text-secondary)] hover:!bg-[var(--surface-card)] hover:!text-[var(--foreground)]"
            />
          </Tooltip>
        </div>
      </div>

      {/* CodeMirror Editor Area */}
      <CodeMirror
        ref={editorRef}
        value={value}
        height={isExpanded ? "620px" : "420px"}
        theme={editorTheme}
        extensions={extensions}
        editable={!disabled}
        readOnly={disabled}
        placeholder={t.liquidEditorPlaceholder}
        basicSetup={{
          autocompletion: true,
          bracketMatching: true,
          closeBrackets: true,
          foldGutter: true,
          highlightActiveLine: true,
          lineNumbers: true,
        }}
        onChange={onChange}
        className="text-[13px] font-mono leading-relaxed selection:bg-[var(--primary-light)]"
      />
    </div>
  );
}
