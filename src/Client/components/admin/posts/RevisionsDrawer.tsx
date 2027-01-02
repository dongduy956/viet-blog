"use client";

import { useState } from "react";
import { Alert, Button, Drawer, Skeleton } from "antd";
import { ArrowLeftOutlined, HistoryOutlined, UndoOutlined } from "@ant-design/icons";
import { AdminEmptyState } from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import type { PostRevision } from "@/libs/api";
import { getApiErrorMessage } from "@/libs/api/base";
import { loadPostRevision, usePostRevisions } from "@/services/postService";
import { ArticleContent } from "./PostPreview";

/** Older versions of a post. Nothing changes before the person saves the post again. */
export function RevisionsDrawer({ postId, onClose, onUse }: {
  postId: string;
  onClose: () => void;
  /** Absent for people who may only read the post. */
  onUse?: (revision: PostRevision) => void;
}) {
  const { locale, dict } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const query = usePostRevisions(postId, true);
  const revisions = query.data?.revisions ?? [];
  const [opened, setOpened] = useState<PostRevision>();
  const [loading, setLoading] = useState<number>();
  const [error, setError] = useState("");
  const date = (value: string) => new Date(value).toLocaleString(locale, { dateStyle: "medium", timeStyle: "short" });

  async function open(revision: PostRevision) {
    setLoading(revision.id);
    setError("");
    try {
      setOpened(await loadPostRevision(postId, revision.id));
    } catch (failure) {
      setError(getApiErrorMessage(failure, dict.common.cannotLoadData));
    } finally {
      setLoading(undefined);
    }
  }

  return (
    <Drawer open onClose={onClose} size="min(760px, 100vw)" title={opened
      ? t(`Phiên bản ${opened.revisionNumber}`, `Version ${opened.revisionNumber}`) : t("Lịch sử phiên bản", "Version history")}
      footer={opened && onUse && (
        <div className="flex flex-wrap items-center justify-between gap-3">
          <span className="text-[13px] text-text-secondary">{t("Bài viết chỉ thay đổi sau khi bạn bấm lưu.", "The post changes only when you save it.")}</span>
          <Button type="primary" icon={<UndoOutlined />} onClick={() => onUse(opened)}>{t("Dùng phiên bản này", "Use this version")}</Button>
        </div>
      )}>
      {error && <Alert type="error" showIcon title={error} className="mb-4!" />}
      {opened ? (
        <div className="space-y-5">
          <Button type="text" icon={<ArrowLeftOutlined />} onClick={() => setOpened(undefined)}>{t("Tất cả phiên bản", "All versions")}</Button>
          <p className="m-0 text-[13px] text-text-secondary">{date(opened.createdAt)}{opened.editorName && ` · ${opened.editorName}`}</p>
          <ArticleContent values={opened} />
        </div>
      ) : query.error ? (
        <Alert type="error" showIcon title={dict.common.cannotLoadData} action={<Button size="small" onClick={() => void query.mutate()}>{dict.common.retry}</Button>} />
      ) : query.isLoading ? <Skeleton active paragraph={{ rows: 8 }} /> : !revisions.length ? (
        <AdminEmptyState icon={<HistoryOutlined />} title={t("Chưa có phiên bản nào", "No versions yet")}
          description={t("Mỗi lần bạn lưu nội dung mới, phiên bản được giữ lại ở đây.", "Each time you save new text, the version is kept here.")} />
      ) : (
        <ul className="m-0 list-none divide-y divide-(--border-subtle) p-0">
          {revisions.map((revision, index) => (
            <li key={revision.id} className="flex flex-wrap items-center justify-between gap-3 py-3.5">
              <div className="min-w-0 flex-1">
                <strong className="block wrap-anywhere">{revision.title}</strong>
                <span className="text-[13px] text-text-secondary">
                  {index === 0 ? t("Bản hiện tại", "Current version") : t(`Phiên bản ${revision.revisionNumber}`, `Version ${revision.revisionNumber}`)}
                  {" · "}{date(revision.createdAt)}{revision.editorName && ` · ${revision.editorName}`}
                </span>
              </div>
              <Button loading={loading === revision.id} disabled={loading !== undefined} onClick={() => void open(revision)}
                aria-label={t(`Xem phiên bản ${revision.revisionNumber}`, `View version ${revision.revisionNumber}`)}>{t("Xem", "View")}</Button>
            </li>
          ))}
        </ul>
      )}
    </Drawer>
  );
}
