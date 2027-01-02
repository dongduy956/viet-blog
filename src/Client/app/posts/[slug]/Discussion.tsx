import { useEffect, useRef, useState, useSyncExternalStore } from "react";
import Link from "next/link";
import { App } from "antd";
import { ArrowRightOutlined, MessageOutlined } from "@ant-design/icons";
import type { CommentDto, CurrentUserProfile } from "@/libs/api";
import { useLanguage } from "@/contexts/LanguageContext";
import { useCreateComment, usePendingComments, type usePostComments } from "@/services/postService";
import { useSiteSettings } from "@/services/settingsService";
import { usePublicAuthorProfiles } from "@/services/userService";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { InfiniteScrollTrigger } from "@/components/public/InfiniteScrollTrigger";
import { CommentEntry, commentAnchor } from "./CommentEntry";
import { CommentForm } from "./CommentForm";

const MAX_PAGES_FOR_LINK = 10;

function subscribeToHash(onChange: () => void) {
  window.addEventListener("hashchange", onChange);
  return () => window.removeEventListener("hashchange", onChange);
}

/** The comment that a notification links to, 0 without one. */
function useLinkedComment() {
  const hash = useSyncExternalStore(subscribeToHash, () => window.location.hash, () => "");
  return Number(/^#comment-(\d+)$/.exec(hash)?.[1] ?? 0);
}

export function Discussion({ postId, query, user, loginUrl }: {
  postId: number;
  query: ReturnType<typeof usePostComments>;
  user: CurrentUserProfile | null;
  loginUrl: string;
}) {
  const { dict, locale } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const { message } = App.useApp();
  const { commentsEnabled, commentApprovalRequired } = useSiteSettings();
  const { trigger } = useCreateComment();
  const [posted, setPosted] = useState<CommentDto[]>([]);
  const { pending, mutate: refreshPending } = usePendingComments(postId, !!user && commentApprovalRequired);
  const comments = query.data?.comments ?? [];
  const shown = new Set(comments.flatMap(comment => [comment.id, ...(comment.replies ?? []).map(reply => reply.id)]));
  // New comments come last in the list, which can be some pages away.
  const own = [...pending, ...posted.filter(item => !pending.some(other => other.id === item.id))]
    .filter(item => !shown.has(item.id));
  const authors = usePublicAuthorProfiles([...comments.flatMap(comment => [comment, ...comment.replies ?? []]), ...own].map(item => item.userId));
  const profiles = new Map(authors.data?.map(profile => [profile.id, profile]));
  const labels = dict.postDetail;

  const linked = useLinkedComment();
  const reached = useRef(0);
  const extraPages = useRef(0);
  const { hasMore, isLoadingMore, loadMore, mutate } = query;
  const linkedShown = linked > 0 && shown.has(linked);
  const ready = !!query.data;
  useEffect(() => {
    if (!linked || !ready || reached.current === linked) return;
    if (linkedShown) {
      reached.current = linked;
      document.getElementById(commentAnchor(linked))?.scrollIntoView({ block: "center" });
    } else if (hasMore && !isLoadingMore && extraPages.current < MAX_PAGES_FOR_LINK) {
      extraPages.current += 1;
      loadMore();
    }
  }, [linked, linkedShown, ready, hasMore, isLoadingMore, loadMore]);
  useEffect(() => {
    const refresh = () => {
      extraPages.current = 0;
      void mutate().catch(() => undefined);
    };
    return subscribeToHash(refresh);
  }, [mutate]);

  function refresh() {
    void query.mutate().catch(() => undefined);
    if (commentApprovalRequired) void refreshPending().catch(() => undefined);
  }

  async function send(content: string, parentId?: number) {
    const created = await trigger({ postId, content, parentId });
    const waiting = created.status === "pending";
    if (user && (waiting || !parentId))
      setPosted(current => [{
        id: created.id, postId, userId: user.id, content: created.content, parentId,
        createdAt: created.createdAt, status: created.status ?? "approved",
      }, ...current]);
    message.success(waiting
      ? t("Đã gửi. Bình luận sẽ hiện sau khi được duyệt.", "Sent. Your comment appears once it is approved.")
      : labels.commentSuccess);
    refresh();
  }

  function changed(comment: CommentDto, result: string) {
    setPosted(current => current.filter(item => item.id !== comment.id));
    message.success(result === "deleted" ? t("Đã xóa bình luận.", "Comment deleted.")
      : result === "pending" ? t("Đã lưu. Bình luận chờ duyệt lại trước khi hiển thị.", "Saved. The comment needs approval again before it is shown.")
      : t("Đã lưu bình luận.", "Comment saved."));
    refresh();
  }

  const entry = (comment: CommentDto) => (
    <CommentEntry comment={comment} user={user} profiles={profiles} loginUrl={loginUrl} highlighted={comment.id === linked}
      onChanged={result => changed(comment, result)} onReply={(target, text) => send(text, target.id)} />
  );

  return (
    <section id="comments" aria-labelledby="discussion-title" className="scroll-mt-28 space-y-5">
      <h2 id="discussion-title" className="flex items-center gap-3 text-xl font-bold tracking-tight sm:text-2xl">
        <MessageOutlined aria-hidden className="text-primary-ink" />{labels.comments}
        {query.data && <span className="rounded-full bg-(--primary-light) px-3 py-1 text-sm text-primary-ink">{query.data.totalCount ?? comments.length}</span>}
      </h2>
      {!commentsEnabled ? (
        <p className="rounded-2xl bg-(--surface-muted) p-5 text-sm leading-relaxed text-text-secondary">{labels.commentsClosed}</p>
      ) : user ? (
        <div className="space-y-3">
          {commentApprovalRequired && <p className="text-sm text-text-secondary">{t("Bình luận được duyệt trước khi hiển thị.", "Comments are checked before they appear.")}</p>}
          <CommentForm label={t("Viết bình luận", "Write a comment")} placeholder={labels.commentPlaceholderAuth}
            submitLabel={labels.submitComment} onSubmit={text => send(text)} />
        </div>
      ) : (
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-(--primary-light) p-5">
          <p className="text-sm leading-relaxed text-text-secondary">{labels.commentLoginPrompt}</p>
          <Link href={loginUrl} className="inline-flex min-h-11 items-center gap-2 rounded-full bg-primary! px-5 text-sm font-semibold text-white! hover:bg-(--primary-hover)!">
            {dict.nav.login}<ArrowRightOutlined aria-hidden />
          </Link>
        </div>
      )}
      {own.length > 0 && (
        <ul aria-label={t("Bình luận bạn vừa gửi", "Comments you just sent")} className="space-y-4 rounded-2xl border border-(--border-subtle) p-4 sm:p-5">
          {own.map(comment => <li key={comment.id}>{entry(comment)}</li>)}
        </ul>
      )}
      <PublicRequestState loading={query.isLoading} error={!query.data && query.error} onRetry={() => void query.mutate().catch(() => undefined)} />
      {commentsEnabled && query.data && !comments.length && !own.length && <p className="py-5 text-center text-sm text-text-secondary">{labels.noComments}</p>}
      <ul className="divide-y divide-(--border-subtle)">
        {comments.map(comment => (
          <li key={comment.id} className="space-y-4 py-5">
            {entry(comment)}
            {!!comment.replies?.length && (
              <ul aria-label={t("Câu trả lời", "Replies")} className="ml-4 space-y-4 border-l-2 border-(--border-subtle) pl-3 sm:ml-5 sm:pl-6">
                {comment.replies.map(reply => <li key={reply.id}>{entry(reply)}</li>)}
              </ul>
            )}
          </li>
        ))}
      </ul>
      {query.data && <InfiniteScrollTrigger hasMore={query.hasMore} loading={query.isLoadingMore} onLoadMore={query.loadMore} error={query.error} />}
    </section>
  );
}
