"use client";

import { useState } from "react";
import { DesktopOutlined, MobileOutlined } from "@ant-design/icons";
import { Modal, Segmented } from "antd";
import { MarkdownRenderer } from "@/components/public/MarkdownRenderer";
import { useLanguage } from "@/contexts/LanguageContext";
import type { PostFormValues } from "@/services/postFormHelpers";
import styles from "./editor.module.css";

interface ArticleProps {
  values: PostFormValues;
  category?: string;
  author?: string;
}

export function ArticleContent({ values, category, author }: ArticleProps) {
  const { locale } = useLanguage();
  const vi = locale === "vi";
  return (
    <article className={styles.article}>
      {(category || author) && (
        <div className="mb-4 flex flex-wrap items-center gap-3 text-sm text-text-secondary">
          {category && <span className="rounded-full bg-(--primary-light) px-3 py-1 font-medium text-primary-ink">{category}</span>}
          {author}
        </div>
      )}
      <h2>{values.title?.trim() || (vi ? "Bài viết chưa có tiêu đề" : "Untitled post")}</h2>
      {values.summary && <p className={styles.lead}>{values.summary}</p>}
      {values.content?.trim()
        ? <MarkdownRenderer content={values.content} className="text-[17px]" linksInNewTab />
        : <p className="text-text-secondary">{vi ? "Chưa có nội dung." : "No content yet."}</p>}
    </article>
  );
}

export function PostPreview({
  open, onClose, ...article
}: ArticleProps & { open: boolean; onClose: () => void }) {
  const { locale } = useLanguage();
  const vi = locale === "vi";
  const [device, setDevice] = useState<"desktop" | "mobile">("desktop");
  return (
    <Modal
      open={open}
      onCancel={onClose}
      footer={null}
      centered
      destroyOnHidden
      width={920}
      rootClassName={styles.preview}
      title={
        <div className="flex flex-wrap items-center justify-between gap-2 pr-9">
          {vi ? "Xem trước bài viết" : "Post preview"}
          <Segmented<"desktop" | "mobile">
            className="max-sm:!hidden"
            value={device}
            onChange={setDevice}
            aria-label={vi ? "Thiết bị xem trước" : "Preview device"}
            options={[
              { value: "desktop", icon: <DesktopOutlined />, label: vi ? "Máy tính" : "Desktop" },
              { value: "mobile", icon: <MobileOutlined />, label: vi ? "Điện thoại" : "Mobile" },
            ]}
          />
        </div>
      }
    >
      <div className={styles.previewBody} data-device={device}>
        {open && <ArticleContent {...article} />}
      </div>
    </Modal>
  );
}
