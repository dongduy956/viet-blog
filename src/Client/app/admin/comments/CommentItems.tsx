import Link from "next/link";
import { Avatar, Button, Drawer, Dropdown, Spin, type MenuProps } from "antd";
import {
  CheckOutlined,
  CloseCircleOutlined,
  DeleteOutlined,
  EllipsisOutlined,
  EyeOutlined,
  FileTextOutlined,
  StopOutlined,
} from "@ant-design/icons";
import { AdminStatusBadge, type AdminStatusTone } from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import { cdnThumbnail } from "@/libs/cdnImage";
import type { CommentDto, CommentStatus } from "@/libs/api";
import styles from "./comments.module.css";

const STATUS_TONES: Record<CommentStatus, AdminStatusTone> = {
  pending: "warning",
  approved: "success",
  spam: "danger",
  rejected: "neutral",
};

function formatDate(value: string | undefined, locale: "vi" | "en") {
  if (!value) return "—";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "—";

  return new Intl.DateTimeFormat(locale === "vi" ? "vi-VN" : "en-US", {
    dateStyle: "short",
    timeStyle: "short",
  }).format(date);
}

function initials(value: string) {
  return (
    value
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((part) => part[0]?.toUpperCase())
      .join("") || "?"
  );
}

export interface CommentItem {
  comment: CommentDto;
  name: string;
  detail: string;
  avatar?: string;
}

export function CommentBadge({ status }: { status: CommentStatus }) {
  const { dict: { adminComments: labels } } = useLanguage();
  const names = {
    pending: labels.filterPending,
    approved: labels.filterApproved,
    rejected: labels.filterRejected,
    spam: labels.filterSpam,
  };
  return <AdminStatusBadge tone={STATUS_TONES[status]} label={names[status]} />;
}

export function CommentPost({ comment }: { comment: CommentDto }) {
  const { dict } = useLanguage();
  const title = comment.postTitle || dict.adminComments.colPost;
  return (
    <div className={styles.post}>
      <span className={styles.meta}>
        <FileTextOutlined /> {dict.adminComments.colPost} #{comment.postId}
      </span>
      {comment.postSlug ? (
        <Link href={`/posts/${comment.postSlug}`} target="_blank" rel="noopener" title={title}>
          {title}
        </Link>
      ) : <span>{title}</span>}
    </div>
  );
}

function Sender({ item, full }: { item: CommentItem; full?: boolean }) {
  const { locale } = useLanguage();
  const { name, avatar, detail, comment } = item;
  return (
    <span className={styles.sender}>
      <Avatar src={cdnThumbnail(avatar)} size={full ? 44 : 36} className={styles.avatar}>
        {initials(name)}
      </Avatar>
      <span className="min-w-0">
        <strong title={name}>{name}</strong>
        <span className={styles.detail} title={detail}>{detail}</span>
      </span>
      {!full && (
        <span className={styles.stamp}>
          <time dateTime={comment.createdAt}>{formatDate(comment.createdAt, locale)}</time>
          <Thread comment={comment} />
        </span>
      )}
    </span>
  );
}

function Thread({ comment }: { comment: CommentDto }) {
  const { locale } = useLanguage();
  return (
    <span className={styles.meta}>
      #{comment.id}
      {!!comment.parentId && (
        <span>↳ {locale === "vi" ? "Phản hồi" : "Reply to"} #{comment.parentId}</span>
      )}
    </span>
  );
}

export function CommentPreview({ item, onOpen }: { item: CommentItem; onOpen: () => void }) {
  const { locale } = useLanguage();
  const { comment } = item;
  return (
    <div className={styles.preview}>
      <button
        type="button"
        className={styles.open}
        aria-label={`${locale === "vi" ? "Xem bình luận" : "View comment"} #${comment.id}`}
        onClick={onOpen}
      >
        <Sender item={item} />
        <span className={styles.excerpt}>{comment.content}</span>
      </button>
      <div className={styles.inlinePost}><CommentPost comment={comment} /></div>
    </div>
  );
}

interface Moderation {
  busy: boolean;
  loading: boolean;
  onStatus?: (status: CommentStatus) => void;
  onDelete?: () => void;
}

export function CommentActions({
  status, onOpen, onStatus, onDelete, busy, loading,
}: Moderation & { status: CommentStatus; onOpen: () => void }) {
  const { locale, dict: { adminComments: labels, common } } = useLanguage();
  const details = locale === "vi" ? "Chi tiết" : "Details";
  const approve = onStatus && status === "pending";
  const items: MenuProps["items"] = [];
  if (approve) items.push({ key: "open", icon: <EyeOutlined />, label: details, onClick: onOpen });
  if (onStatus) {
    if (!approve && status !== "approved") {
      items.push({ key: "approve", icon: <CheckOutlined />, label: labels.approve, onClick: () => onStatus("approved") });
    }
    if (status !== "rejected") {
      items.push({ key: "reject", icon: <CloseCircleOutlined />, label: labels.reject, onClick: () => onStatus("rejected") });
    }
    if (status !== "spam") {
      items.push({ key: "spam", icon: <StopOutlined />, label: labels.markSpam, onClick: () => onStatus("spam") });
    }
  }
  if (onDelete) {
    if (items.length) items.push({ type: "divider" });
    items.push({ key: "delete", danger: true, icon: <DeleteOutlined />, label: common.delete, onClick: onDelete });
  }
  return (
    <div className={styles.actions}>
      <Button
        type={approve ? "primary" : "default"}
        icon={approve ? <CheckOutlined /> : <EyeOutlined />}
        onClick={approve ? () => onStatus("approved") : onOpen}
        disabled={busy}
        loading={loading}
      >
        {approve ? labels.approve : details}
      </Button>
      {items.length > 0 && (
        <Dropdown menu={{ items }} trigger={["click"]} placement="bottomRight" disabled={busy}>
          <Button aria-label={labels.colActions} icon={<EllipsisOutlined />} disabled={busy} />
        </Dropdown>
      )}
    </div>
  );
}

export function CommentDetails({
  item, onClose, onStatus, onDelete, busy, loading,
}: Moderation & { item?: CommentItem; onClose: () => void }) {
  const { locale, dict: { adminComments: labels, common } } = useLanguage();
  const comment = item?.comment;
  return (
    <Drawer
      rootClassName="admin-form-drawer"
      size="min(520px, 100vw)"
      title={locale === "vi" ? "Chi tiết bình luận" : "Comment details"}
      open={!!item}
      onClose={onClose}
      destroyOnHidden
      footer={(onStatus || onDelete) && comment && (
        <div className={styles.footer}>
          {loading && <Spin size="small" />}
          {onDelete && (
            <Button danger disabled={busy} icon={<DeleteOutlined />} onClick={onDelete}>
              {common.delete}
            </Button>
          )}
          {onStatus && comment.status !== "spam" && (
            <Button disabled={busy} icon={<StopOutlined />} onClick={() => onStatus("spam")}>
              {labels.bulkSpam}
            </Button>
          )}
          {onStatus && comment.status !== "rejected" && (
            <Button disabled={busy} onClick={() => onStatus("rejected")}>{labels.reject}</Button>
          )}
          {onStatus && comment.status !== "approved" && (
            <Button type="primary" disabled={busy} icon={<CheckOutlined />} onClick={() => onStatus("approved")}>
              {labels.approve}
            </Button>
          )}
        </div>
      )}
    >
      {item && comment && (
        <div className={styles.full}>
          <div className="flex flex-wrap items-center justify-between gap-3">
            <Thread comment={comment} />
            <CommentBadge status={comment.status} />
          </div>
          <Sender item={item} full />
          <time dateTime={comment.createdAt}>{formatDate(comment.createdAt, locale)}</time>
          <p>{comment.content}</p>
          <CommentPost comment={comment} />
        </div>
      )}
    </Drawer>
  );
}
