import { useState, type FormEvent } from "react";
import Link from "next/link";
import { MediaImage } from "@/components/common/MediaImage";
import { App } from "antd";
import { ArrowRightOutlined, MessageOutlined, SendOutlined } from "@ant-design/icons";
import type { CurrentUserProfile } from "@/libs/api";
import { AVATAR_PLACEHOLDER } from "@/libs/publicContent";
import { useLanguage } from "@/contexts/LanguageContext";
import { useCreateComment, type usePostComments } from "@/services/postService";
import { usePublicAuthorProfiles } from "@/services/userService";
import { useSiteSettings } from "@/services/settingsService";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { InfiniteScrollTrigger } from "@/components/public/InfiniteScrollTrigger";

export function Discussion({ postId, query, user, loginUrl }: {
  postId: number;
  query: ReturnType<typeof usePostComments>;
  user: CurrentUserProfile | null;
  loginUrl: string;
}) {
  const { dict, locale } = useLanguage();
  const { message } = App.useApp();
  const { commentsEnabled } = useSiteSettings();
  const { trigger, isMutating } = useCreateComment();
  const [text, setText] = useState("");
  const comments = query.data?.comments ?? [];
  const authors = usePublicAuthorProfiles(comments.map(comment => comment.userId));
  const profiles = new Map(authors.data?.map(profile => [profile.id, profile]));
  const labels = dict.postDetail;

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!user || isMutating || !text.trim()) return;
    try {
      const created = await trigger({ postId, content: text.trim() });
      setText("");
      message.success(created.status === "pending" ? labels.commentPending : labels.commentSuccess);
      void query.mutate().catch(() => undefined);
    } catch {
      message.error(labels.commentError);
    }
  }

  return (
    <section id="comments" aria-labelledby="discussion-title" className="scroll-mt-28 space-y-5">
      <h2 id="discussion-title" className="flex items-center gap-3 text-xl font-bold tracking-tight sm:text-2xl">
        <MessageOutlined aria-hidden className="text-primary-ink" />{labels.comments}
        {query.data && <span className="rounded-full bg-(--primary-light) px-3 py-1 text-sm text-primary-ink">{query.data.totalCount ?? comments.length}</span>}
      </h2>
      {!commentsEnabled ? (
        <p className="rounded-2xl bg-(--surface-muted) p-5 text-sm leading-relaxed text-text-secondary">{labels.commentsClosed}</p>
      ) : user ? (
        <form onSubmit={submit} className="space-y-3">
          <textarea aria-label={labels.comments} disabled={isMutating} rows={4} maxLength={5000}
            value={text} onChange={event => setText(event.target.value)}
            placeholder={labels.commentPlaceholderAuth}
            className="block w-full resize-y rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-4 text-base leading-relaxed placeholder:text-text-secondary focus:border-primary-ink" />
          <div className="flex flex-wrap items-center justify-between gap-2">
            <span className="text-xs text-text-secondary tabular-nums">{text.length} / 5000</span>
            <button type="submit" disabled={isMutating || !text.trim()}
              className="inline-flex min-h-11 cursor-pointer items-center gap-2 rounded-full bg-primary px-5 text-sm font-semibold text-white hover:bg-(--primary-hover) disabled:cursor-not-allowed disabled:opacity-50">
              {isMutating ? labels.submittingComment : labels.submitComment}<SendOutlined aria-hidden />
            </button>
          </div>
        </form>
      ) : (
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-(--primary-light) p-5">
          <p className="text-sm leading-relaxed text-text-secondary">{labels.commentLoginPrompt}</p>
          <Link href={loginUrl} className="inline-flex min-h-11 items-center gap-2 rounded-full bg-primary! px-5 text-sm font-semibold text-white! hover:bg-(--primary-hover)!">
            {dict.nav.login}<ArrowRightOutlined aria-hidden />
          </Link>
        </div>
      )}
      <PublicRequestState loading={query.isLoading} error={!query.data && query.error} onRetry={() => void query.mutate().catch(() => undefined)} />
      {commentsEnabled && query.data && !comments.length && <p className="py-5 text-center text-sm text-text-secondary">{labels.noComments}</p>}
      <ul className="divide-y divide-(--border-subtle)">
        {comments.map(comment => {
          const profile = profiles.get(comment.userId) ?? (user?.id === comment.userId ? user : undefined);
          const name = comment.authorName?.trim() || profile?.displayName || profile?.username || labels.reader;
          return (
            <li key={comment.id} className="flex gap-3 py-5 sm:gap-4">
              <MediaImage src={profile?.avatarUrl || AVATAR_PLACEHOLDER} width={44} height={44} alt="" className="size-10 shrink-0 rounded-full object-cover sm:size-11" />
              <div className="min-w-0 flex-1">
                <div className="flex flex-wrap items-center gap-x-3 gap-y-1">
                  <span className="text-[15px] font-bold wrap-anywhere">{name}</span>
                  {comment.createdAt && <time dateTime={comment.createdAt} className="text-[13px] text-text-secondary">{new Date(comment.createdAt).toLocaleDateString(locale)}</time>}
                </div>
                <p className="mt-1.5 text-[15px] leading-relaxed whitespace-pre-wrap wrap-anywhere sm:text-base">{comment.content}</p>
              </div>
            </li>
          );
        })}
      </ul>
      {query.data && <InfiniteScrollTrigger hasMore={query.hasMore} loading={query.isLoadingMore} onLoadMore={query.loadMore} error={query.error} />}
    </section>
  );
}
