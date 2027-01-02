"use client";

import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { Alert, App, Button, type TableColumnsType } from "antd";
import { DeleteOutlined, UndoOutlined } from "@ant-design/icons";
import { AdminDataSurface, AdminEmptyState, AdminFilterBar, AdminPageHeader } from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import type { PostDto } from "@/libs/api";
import { getApiErrorMessage } from "@/libs/api/base";
import { restorePost, useDeletedPosts } from "@/services/postService";

export default function DeletedPostsPage() {
  const { locale, dict } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const { message } = App.useApp();
  const router = useRouter();
  const [input, setInput] = useState("");
  const [search, setSearch] = useState("");
  const [restoring, setRestoring] = useState<number>();
  const query = useDeletedPosts(search);
  const posts = query.data?.posts ?? [];

  useEffect(() => {
    if (input.trim() === search) return;
    const timer = setTimeout(() => setSearch(input.trim()), 300);
    return () => clearTimeout(timer);
  }, [input, search]);

  async function restore(post: PostDto) {
    setRestoring(post.id);
    try {
      const restored = await restorePost(post.id);
      message.success({
        content: (
          <span>
            {t("Đã khôi phục thành bản nháp.", "Restored as a draft.")}{" "}
            <Button type="link" size="small" onClick={() => router.push(`/admin/posts/${restored.id}`)}>{t("Mở bài viết", "Open the post")}</Button>
          </span>
        ),
        duration: 6,
      });
      await query.mutate();
    } catch (failure) {
      message.error(getApiErrorMessage(failure, dict.common.errorOccurred));
    } finally {
      setRestoring(undefined);
    }
  }

  const date = (value?: string) => value ? new Date(value).toLocaleString(locale, { dateStyle: "medium", timeStyle: "short" }) : "—";
  const identity = (post: PostDto) => (
    <div className="min-w-0">
      <strong className="block wrap-anywhere">{post.title}</strong>
      <span className="text-[13px] wrap-anywhere text-text-secondary">/posts/{post.slug}{post.authorName && ` · ${post.authorName}`}</span>
    </div>
  );
  const action = (post: PostDto) => (
    <Button icon={<UndoOutlined />} loading={restoring === post.id} disabled={restoring !== undefined} onClick={() => void restore(post)}
      aria-label={t(`Khôi phục ${post.title}`, `Restore ${post.title}`)}>{t("Khôi phục", "Restore")}</Button>
  );
  const columns: TableColumnsType<PostDto> = [
    { title: dict.adminPosts.colTitle, key: "title", render: (_, post) => identity(post) },
    { title: t("Ngày xóa", "Deleted"), key: "deleted", width: 200, render: (_, post) => date(post.deletedAt) },
    { title: dict.adminPosts.colActions, key: "actions", width: 160, align: "right", render: (_, post) => action(post) },
  ];
  const empty = (
    <AdminEmptyState icon={<DeleteOutlined />}
      title={search ? dict.admin.noResults : t("Thùng rác trống", "The trash is empty")}
      description={search ? undefined : t("Bài viết bạn xóa sẽ nằm ở đây để có thể khôi phục.", "Posts that you delete are kept here, so that you can restore them.")} />
  );

  return (
    <div className="w-full min-w-0 space-y-4">
      <AdminPageHeader title={t("Thùng rác", "Trash")} backHref="/admin/posts" backLabel={dict.adminPosts.backToList}
        subtitle={t("Bài khôi phục trở thành bản nháp, độc giả chưa xem được cho đến khi bạn xuất bản lại.", "A restored post becomes a draft. Readers see it once you publish it again.")}
        count={query.data ? query.data.totalCount ?? posts.length : undefined} countLabel={dict.common.posts} />
      <AdminFilterBar search={{ value: input, onChange: setInput, placeholder: dict.adminPosts.searchPlaceholder }} />
      {query.error && <Alert type="error" showIcon title={dict.common.cannotLoadData} description={getApiErrorMessage(query.error)}
        action={<Button size="small" onClick={() => void query.mutate()}>{dict.common.retry}</Button>} />}
      {(!query.error || query.data) && (
        <AdminDataSurface<PostDto> loading={query.isLoading} dataSource={posts} columns={columns} rowKey="id"
          mobileEmpty={empty} tableLocale={{ emptyText: empty }}
          renderMobileCard={post => <div className="space-y-3">{identity(post)}<div className="flex items-center justify-between gap-3"><span className="text-[13px] text-text-secondary">{date(post.deletedAt)}</span>{action(post)}</div></div>} />
      )}
      {posts.length === 50 && <p className="m-0 text-[13px] text-text-secondary">{t("Chỉ hiển thị 50 bài xóa gần nhất. Hãy tìm theo tiêu đề để thấy bài cũ hơn.", "Only the 50 latest are shown. Search by title to find older ones.")}</p>}
    </div>
  );
}
