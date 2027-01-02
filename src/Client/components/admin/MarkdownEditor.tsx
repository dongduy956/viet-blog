"use client";

import React, { useEffect, useState, useCallback, useRef } from "react";
import dynamic from "next/dynamic";
import { App } from "antd";
import { useTheme } from "@/contexts/ThemeContext";
import { useLanguage } from "@/contexts/LanguageContext";
import type { ExposeParam, StaticTextDefaultValue } from "md-editor-rt";
import "md-editor-rt/lib/style.css";

const vietnamese: StaticTextDefaultValue = {
  toolbarTips: {
    bold: "In đậm", underline: "Gạch chân", italic: "In nghiêng", strikeThrough: "Gạch ngang",
    title: "Tiêu đề", sub: "Chỉ số dưới", sup: "Chỉ số trên", quote: "Trích dẫn",
    unorderedList: "Danh sách không thứ tự", orderedList: "Danh sách có thứ tự", task: "Danh sách công việc",
    codeRow: "Mã nội dòng", code: "Khối mã", link: "Liên kết", image: "Hình ảnh", table: "Bảng",
    revoke: "Hoàn tác", next: "Làm lại", save: "Lưu",
    prettier: "Định dạng", pageFullscreen: "Mở rộng trình soạn thảo", fullscreen: "Toàn màn hình",
    catalog: "Mục lục", preview: "Xem trước", previewOnly: "Chỉ xem trước", htmlPreview: "Xem HTML", github: "Mã nguồn",
  },
  titleItem: { h1: "Tiêu đề 1", h2: "Tiêu đề 2", h3: "Tiêu đề 3", h4: "Tiêu đề 4", h5: "Tiêu đề 5", h6: "Tiêu đề 6" },
  imgTitleItem: { link: "Liên kết ảnh", upload: "Tải ảnh lên", clip2upload: "Cắt và tải ảnh lên" },
  linkModalTips: { linkTitle: "Chèn liên kết", imageTitle: "Chèn ảnh", descLabel: "Mô tả", descLabelPlaceHolder: "Nhập mô tả", urlLabel: "Địa chỉ", urlLabelPlaceHolder: "Nhập địa chỉ", buttonOK: "Xác nhận" },
  clipModalTips: { title: "Cắt ảnh", buttonUpload: "Tải lên" },
  copyCode: { text: "Sao chép mã", successTips: "Đã sao chép", failTips: "Sao chép thất bại" },
  footer: { markdownTotal: "Số ký tự", scrollAuto: "Cuộn đồng bộ" },
};

function MarkdownLoading() {
  const { locale } = useLanguage();
  return <span>{locale === "vi" ? "Đang tải trình soạn thảo..." : "Loading editor..."}</span>;
}

// Dynamic import with SSR disabled to guarantee Next.js App Router compatibility
const MdEditor = dynamic(
  () => import("md-editor-rt").then((mod) => {
    mod.config({ editorConfig: { languageUserDefined: { "vi-VN": vietnamese } } });
    return mod.MdEditor;
  }),
  {
    ssr: false,
    loading: () => (
      <div className="w-full h-96 rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-muted)] flex flex-col items-center justify-center gap-2 text-[var(--text-secondary)] text-xs animate-pulse">
        <div className="w-6 h-6 rounded-full border-2 border-[#235c52] dark:border-[#34d399] border-t-transparent animate-spin" />
        <MarkdownLoading />
      </div>
    ),
  }
);

export interface MarkdownEditorProps {
  id?: string;
  value?: string;
  onChange?: (value: string) => void;
  placeholder?: string;
  height?: string | number;
  className?: string;
  readOnly?: boolean;
  /** Returns the addresses to insert. Without it, images can only be added by address. */
  onUploadImages?: (files: File[]) => Promise<string[]>;
}

export const MarkdownEditor: React.FC<MarkdownEditorProps> = ({
  id,
  value = "",
  onChange,
  placeholder,
  height = "480px",
  className = "",
  readOnly = false,
  onUploadImages,
}) => {
  const { isDark } = useTheme();
  const { locale } = useLanguage();
  const { message } = App.useApp();
  const editor = useRef<ExposeParam | null>(null);
  const [compact, setCompact] = useState<boolean | null>(null);
  const [moreTools, setMoreTools] = useState(false);

  useEffect(() => {
    const screen = window.matchMedia("(max-width: 767px)");
    const sync = () => {
      setCompact(screen.matches);
      editor.current?.togglePreviewOnly(false);
      editor.current?.togglePreview(false);
    };
    sync();
    screen.addEventListener("change", sync);
    return () => screen.removeEventListener("change", sync);
  }, []);

  // Runs for the toolbar button, pasted images and dropped images
  const handleUploadImg = useCallback(
    async (files: Array<File>, callback: (urls: Array<string>) => void) => {
      if (readOnly || !files.length) return;
      if (!onUploadImages) {
        void message.error(locale === "vi" ? "Bạn chưa có quyền tải ảnh lên. Hãy chèn ảnh bằng liên kết." : "You cannot upload images. Insert an image by its address instead.");
        return;
      }
      const urls = await onUploadImages(files);
      if (urls.length) {
        callback(urls);
        void message.success(locale === "vi" ? "Đã chèn ảnh. Hãy viết mô tả ảnh trong dấu [ ]." : "Image inserted. Describe it between the [ ] brackets.");
      }
    },
    [locale, message, onUploadImages, readOnly]
  );

  if (compact === null) {
    return (
      <div
        style={{ height }}
        className="w-full rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-muted)] flex items-center justify-center text-[var(--text-secondary)] text-xs animate-pulse"
      >
        <MarkdownLoading />
      </div>
    );
  }

  return (
    <div
      id={id}
      role="group"
      aria-label={locale === "vi" ? "Nội dung Markdown" : "Markdown content"}
      tabIndex={-1}
      className={`markdown-editor-wrapper rounded-xl overflow-hidden border border-[var(--border-subtle)] bg-[var(--surface-card)] transition-colors ${className}`}
    >
      {compact && (
        <button
          type="button"
          className="flex min-h-10 w-full cursor-pointer items-center justify-center gap-1.5 border-b border-(--border-subtle) bg-(--surface-muted) text-xs font-medium text-primary-ink"
          aria-expanded={moreTools}
          onClick={() => setMoreTools(show => !show)}
        >
          {moreTools
            ? (locale === "vi" ? "Thu gọn công cụ" : "Fewer tools")
            : (locale === "vi" ? "Thêm công cụ định dạng" : "More formatting tools")}
          <span aria-hidden="true">{moreTools ? "−" : "+"}</span>
        </button>
      )}
      <MdEditor
        ref={editor}
        modelValue={value}
        onChange={(val: string) => onChange?.(val)}
        onUploadImg={handleUploadImg}
        noUploadImg={!onUploadImages}
        // Readers would only see their source, so the preview does not draw them either.
        noMermaid
        noKatex
        theme={isDark ? "dark" : "light"}
        language={locale === "vi" ? "vi-VN" : "en-US"}
        placeholder={placeholder ?? (locale === "vi" ? "Viết nội dung bài viết tại đây..." : "Write your article content here...")}
        style={{ height }}
        readOnly={readOnly}
        preview={false}
        previewTheme="default"
        codeTheme="atom"
        toolbars={compact && !moreTools ? [
          "bold", "italic", "title", "quote", "unorderedList", "orderedList",
          "link", "image", "revoke", "next", "pageFullscreen", "previewOnly",
        ] : [
          ...(compact ? ["previewOnly" as const] : []),
          "bold",
          "underline",
          "italic",
          "strikeThrough",
          "-",
          "title",
          "sub",
          "sup",
          "quote",
          "unorderedList",
          "orderedList",
          "task",
          "-",
          "codeRow",
          "code",
          "link",
          "image",
          "table",
          "-",
          "revoke",
          "next",
          "=",
          "pageFullscreen",
          "fullscreen",
          ...(!compact ? ["preview" as const] : []),
          "catalog",
        ]}
      />
    </div>
  );
};

