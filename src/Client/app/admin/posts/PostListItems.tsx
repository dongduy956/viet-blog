"use client";

import { useState } from "react";
import { MediaImage } from "@/components/common/MediaImage";
import Link from "next/link";
import { Button, Popconfirm, Tooltip } from "antd";
import {
  BranchesOutlined,
  ClockCircleOutlined,
  DeleteOutlined,
  EditOutlined,
  EyeOutlined,
  FileTextOutlined,
  StarFilled,
} from "@ant-design/icons";
import { AdminStatusBadge } from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import type { PostDto } from "@/libs/api";
import { postState } from "@/services/postFormHelpers";
import styles from "./posts.module.css";

export function NewPostLink() {
  const { dict } = useLanguage();
  return (
    <Link href="/admin/posts/new" className={styles.create}>
      <EditOutlined /> {dict.adminPosts.newPost}
    </Link>
  );
}

export function PostIdentity({ post, cover }: { post: PostDto; cover?: string }) {
  const { dict } = useLanguage();
  const [failedUrl, setFailedUrl] = useState<string>();
  const author = post.authorName?.trim() || `${dict.adminPosts.filterAuthor} #${post.authorId}`;
  return (
    <div className={styles.identity}>
      <span className={styles.cover}>
        {cover && cover !== failedUrl ? (
          <MediaImage
            src={cover}
            alt=""
            fill
            sizes="72px"
            className="object-cover"
            onError={() => setFailedUrl(cover)}
          />
        ) : <FileTextOutlined />}
      </span>
      <div className="min-w-0 flex-1">
        <div className="flex items-start gap-1.5">
          <Link
            href={`/admin/posts/${post.id}`}
            prefetch={false}
            title={`${post.title} · /${post.slug}`}
            className={styles.title}
          >
            {post.title || `#${post.id}`}
          </Link>
          {post.isFeatured && (
            <Tooltip title={dict.adminPosts.featuredLabel}>
              <StarFilled aria-label={dict.adminPosts.featuredLabel} className="mt-1 shrink-0 !text-amber-500" />
            </Tooltip>
          )}
        </div>
        <div className={styles.meta}>
          <span className="truncate" title={author}>{author}</span>
          {post.readingTimeMinutes > 0 && (
            <span className="inline-flex shrink-0 items-center gap-1.5">
              <ClockCircleOutlined /> {post.readingTimeMinutes} {dict.common.minutes}
            </span>
          )}
        </div>
      </div>
    </div>
  );
}

export function Classification({ post }: { post: PostDto }) {
  const { dict } = useLanguage();
  const series = (post.series ?? []).map(item => item.title);
  const tags = (post.tags ?? []).map(tag => "#" + tag.name);
  const details = [...series, ...tags].join(" · ");
  return (
    <div className={styles.taxonomy}>
      <span className={styles.category} title={post.category?.name}>
        {post.category?.name || dict.common.uncategorized}
      </span>
      {details && (
        <Tooltip title={details}>
          <span className={styles.tags} tabIndex={0}>
            {series.length > 0 && <BranchesOutlined />} {details}
          </span>
        </Tooltip>
      )}
    </div>
  );
}

export function PostStatus({ post }: { post: PostDto }) {
  const { dict, locale } = useLanguage();
  const vi = locale === "vi";
  const state = postState(post);
  const badge = {
    published: { tone: "success", label: vi ? "Đã xuất bản" : dict.admin.published },
    scheduled: { tone: "info", label: vi ? "Đã lên lịch" : "Scheduled" },
    archived: { tone: "neutral", label: vi ? "Đã lưu trữ" : "Archived" },
    draft: { tone: "warning", label: dict.admin.draft },
  } as const;
  const created = post.createdAt && new Date(post.createdAt);
  return (
    <div className={styles.status}>
      <AdminStatusBadge {...badge[state]} />
      {state === "scheduled" && post.publishedAt ? (
        <time dateTime={post.publishedAt}>
          {vi ? "Đăng lúc " : "Appears "}{new Date(post.publishedAt).toLocaleString(locale, { dateStyle: "short", timeStyle: "short" })}
        </time>
      ) : created && Number.isFinite(created.getTime()) && (
        <time dateTime={post.createdAt} title={dict.adminPosts.colCreatedAt}>
          <span className="sr-only">{dict.adminPosts.colCreatedAt} </span>
          {created.toLocaleDateString(locale, { year: "numeric", month: "2-digit", day: "2-digit" })}
        </time>
      )}
    </div>
  );
}

export function PostViews({ post }: { post: PostDto }) {
  const { locale } = useLanguage();
  const label = locale === "vi" ? "Lượt xem" : "Views";
  return (
    <span className={styles.views} title={label}>
      <EyeOutlined />
      <span className="sr-only">{label} </span>
      {post.viewCount?.toLocaleString(locale) ?? "—"}
    </span>
  );
}

export function PostActions({
  post, canUpdate, canDelete, onDelete,
}: {
  post: PostDto;
  canUpdate: boolean;
  canDelete: boolean;
  onDelete: (id: number) => Promise<void>;
}) {
  const { dict, locale } = useLanguage();
  const isPublic = postState(post) === "published" && post.slug;
  const view = isPublic ? dict.adminPosts.viewPublic : locale === "vi" ? "Xem chi tiết" : "View details";
  const path = `/admin/posts/${post.id}`;
  return (
    <div className={styles.actions}>
      {(isPublic || !canUpdate) && (
        <Tooltip title={view}>
          <Link
            href={isPublic ? `/posts/${post.slug}` : path}
            target={isPublic ? "_blank" : undefined}
            rel={isPublic ? "noopener noreferrer" : undefined}
            prefetch={false}
            aria-label={view}
          >
            <EyeOutlined />
            <span>{locale === "vi" ? "Xem" : "View"}</span>
          </Link>
        </Tooltip>
      )}
      {canUpdate && (
        <Tooltip title={dict.adminPosts.editPost}>
          <Link href={path} prefetch={false} aria-label={dict.adminPosts.editPost}>
            <EditOutlined />
            <span>{dict.common.edit}</span>
          </Link>
        </Tooltip>
      )}
      {canDelete && (
        <Popconfirm
          title={dict.adminPosts.deleteConfirmTitle}
          description={
            <div className="max-w-64">
              <strong className="mb-1 block wrap-anywhere">{post.title}</strong>
              {dict.adminPosts.deleteConfirmDesc}
            </div>
          }
          onConfirm={() => onDelete(Number(post.id))}
          okText={dict.common.delete}
          cancelText={dict.common.cancel}
          okButtonProps={{ danger: true }}
        >
          <Button type="text" danger icon={<DeleteOutlined />} aria-label={dict.common.delete} title={dict.common.delete} />
        </Popconfirm>
      )}
    </div>
  );
}
