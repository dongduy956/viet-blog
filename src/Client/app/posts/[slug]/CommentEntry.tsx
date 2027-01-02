import { useState } from "react";
import { MediaImage } from "@/components/common/MediaImage";
import { useSiteSettings } from "@/services/settingsService";
import { useRouter } from "next/navigation";
import { App } from "antd";
import {
  ClockCircleOutlined, DeleteOutlined, EditOutlined, FlagOutlined, LikeFilled, LikeOutlined, MessageOutlined,
} from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import type { CommentDto, CurrentUserProfile, PublicUserProfileMessage } from "@/libs/api";
import { AVATAR_PLACEHOLDER } from "@/libs/publicContent";
import { deleteMyComment, likeComment, updateMyComment } from "@/services/postService";
import { CommentForm } from "./CommentForm";
import { ReportCommentDialog } from "./ReportCommentDialog";

export const commentAnchor = (id: number) => `comment-${id}`;

const action = "inline-flex min-h-11 min-w-11 cursor-pointer items-center justify-center gap-1.5 rounded-full px-3 text-[13px] font-semibold text-text-secondary hover:bg-(--surface-muted) hover:text-primary-ink disabled:cursor-progress disabled:opacity-60";

export function CommentEntry({ comment, user, profiles, loginUrl, highlighted, onChanged, onReply }: {
  comment: CommentDto;
  user: CurrentUserProfile | null;
  profiles: ReadonlyMap<number, PublicUserProfileMessage>;
  loginUrl: string;
  /** The link that opened the page points to this comment. */
  highlighted: boolean;
  /** Status after an edit, "deleted" after a removal. */
  onChanged: (result: string) => void;
  onReply: (comment: CommentDto, text: string) => Promise<unknown>;
}) {
  const { dict, locale } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const { message, modal } = App.useApp();
  const router = useRouter();
  const { commentsEnabled } = useSiteSettings();
  const [mode, setMode] = useState<"reply" | "edit" | "report" | null>(null);
  const [liking, setLiking] = useState(false);
  // What the last click changed, until the list itself says the same.
  const [like, setLike] = useState<{ liked: boolean; count: number } | null>(null);
  const liked = like?.liked ?? !!comment.liked;
  const likes = like?.count ?? comment.likeCount ?? 0;
  const mine = !!user && user.id === comment.userId;
  const pending = comment.status === "pending";

  if (comment.isRemoved)
    return (
      <p id={commentAnchor(comment.id)} className="scroll-mt-28 rounded-2xl bg-(--surface-muted) px-4 py-3 text-sm text-text-secondary italic">
        {t("Bình luận này đã bị gỡ.", "This comment was removed.")}
      </p>
    );

  const profile = profiles.get(comment.userId) ?? (mine ? user : undefined);
  const name = comment.authorName?.trim() || profile?.displayName || profile?.username || dict.postDetail.reader;

  async function toggleLike() {
    if (!user) {
      router.push(loginUrl);
      return;
    }
    if (liking) return;
    const before = { liked, count: likes };
    setLiking(true);
    setLike({ liked: !liked, count: Math.max(0, likes + (liked ? -1 : 1)) });
    try {
      const result = await likeComment(comment.id, !liked);
      setLike({ liked: !!result.liked, count: result.likeCount ?? 0 });
    } catch {
      setLike(before);
      message.error(t("Chưa cập nhật được lượt thích.", "The like was not saved."));
    } finally {
      setLiking(false);
    }
  }

  function remove() {
    modal.confirm({
      title: t("Xóa bình luận này?", "Delete this comment?"),
      content: t("Bình luận sẽ biến mất khỏi bài viết và không thể khôi phục.", "It disappears from the post and cannot be restored."),
      okText: t("Xóa bình luận", "Delete comment"),
      cancelText: dict.common.cancel,
      okButtonProps: { danger: true },
      onOk: async () => {
        try {
          await deleteMyComment(comment.id);
          onChanged("deleted");
        } catch {
          message.error(t("Chưa xóa được bình luận. Vui lòng thử lại.", "The comment was not deleted. Please try again."));
        }
      },
    });
  }

  return (
    <div id={commentAnchor(comment.id)}
      className={`flex scroll-mt-28 gap-3 rounded-2xl sm:gap-4 ${highlighted ? "-mx-3 bg-(--primary-light) px-3 py-3" : ""}`}>
      <MediaImage src={profile?.avatarUrl || AVATAR_PLACEHOLDER} width={44} height={44} alt=""
        className={`shrink-0 rounded-full object-cover ${comment.parentId ? "size-8 sm:size-9" : "size-10 sm:size-11"}`} />
      <div className="min-w-0 flex-1">
        <div className="flex flex-wrap items-center gap-x-3 gap-y-1">
          <span className="text-[15px] font-bold wrap-anywhere">{name}</span>
          {comment.createdAt && <time dateTime={comment.createdAt} className="text-[13px] text-text-secondary">{new Date(comment.createdAt).toLocaleDateString(locale)}</time>}
          {comment.editedAt && <span className="text-[13px] text-text-secondary">{t("đã chỉnh sửa", "edited")}</span>}
          {pending && (
            <span className="inline-flex items-center gap-1.5 rounded-full bg-(--surface-muted) px-2.5 py-1 text-xs font-semibold text-text-secondary">
              <ClockCircleOutlined aria-hidden />{t("Chờ duyệt, chỉ bạn nhìn thấy", "Waiting for approval, only you see it")}
            </span>
          )}
        </div>
        {mode === "edit" ? (
          <div className="mt-3">
            <CommentForm label={t("Sửa bình luận", "Edit comment")} initial={comment.content} submitLabel={dict.common.save} autoFocus
              onCancel={() => setMode(null)}
              onSubmit={async text => {
                const result = await updateMyComment(comment.id, text);
                setMode(null);
                onChanged(result.comment.status);
              }} />
          </div>
        ) : <p className="mt-1.5 text-[15px] leading-relaxed whitespace-pre-wrap wrap-anywhere sm:text-base">{comment.content}</p>}

        {mode !== "edit" && (
          <div className="mt-1 -ml-3 flex flex-wrap items-center">
            {!pending && <>
              <button type="button" aria-pressed={liked} disabled={liking} onClick={() => void toggleLike()}
                aria-label={t(`Thích bình luận của ${name}, ${likes} lượt thích`, `Like the comment by ${name}, ${likes} likes`)}
                className={`${action} ${liked ? "text-primary-ink" : ""}`}>
                {liked ? <LikeFilled aria-hidden /> : <LikeOutlined aria-hidden />}
                {likes > 0 && <span className="tabular-nums">{likes.toLocaleString(locale)}</span>}
              </button>
              {commentsEnabled && <button type="button" aria-expanded={mode === "reply"} className={action}
                onClick={() => user ? setMode(mode === "reply" ? null : "reply") : router.push(loginUrl)}>
                <MessageOutlined aria-hidden />{t("Trả lời", "Reply")}
              </button>}
            </>}
            {mine ? <>
              <button type="button" onClick={() => setMode("edit")} className={action}><EditOutlined aria-hidden />{t("Sửa", "Edit")}</button>
              <button type="button" onClick={remove} className={`${action} hover:text-red-700! dark:hover:text-red-300!`}><DeleteOutlined aria-hidden />{dict.common.delete}</button>
            </> : user && (
              <button type="button" onClick={() => setMode("report")} aria-haspopup="dialog" className={action}><FlagOutlined aria-hidden />{t("Báo cáo", "Report")}</button>
            )}
          </div>
        )}
        {commentsEnabled && mode === "reply" && (
          <div className="mt-3">
            <CommentForm label={t(`Trả lời ${name}`, `Reply to ${name}`)} submitLabel={t("Gửi trả lời", "Send reply")} autoFocus
              onCancel={() => setMode(null)}
              onSubmit={async text => { await onReply(comment, text); setMode(null); }} />
          </div>
        )}
        {mode === "report" && <ReportCommentDialog commentId={comment.id} author={name} onClose={() => setMode(null)} />}
      </div>
    </div>
  );
}
