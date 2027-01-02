import { useState } from "react";
import { useRouter } from "next/navigation";
import { App } from "antd";
import { CheckOutlined, MessageOutlined, PlusOutlined, ShareAltOutlined } from "@ant-design/icons";
import { BookmarkIcon } from "@/components/common/BookmarkIcon";
import { refreshReaderData } from "@/components/common/readerCache";
import { useLanguage } from "@/contexts/LanguageContext";
import { useAuthSession } from "@/hooks/useAuthSession";
import { copyText, shareUrl } from "@/libs/shareLink";
import { useSavedPostIds, useSavePost, useUnsavePost } from "@/services/postService";
import { useFollowingUserIds, useFollowUser, useUnfollowUser } from "@/services/userService";

export function FollowButton({ authorId, loginUrl }: { authorId: number; loginUrl: string }) {
  const { dict } = useLanguage();
  const { message } = App.useApp();
  const router = useRouter();
  const { isAuthenticated, user, isSessionLoading } = useAuthSession();
  const ids = useFollowingUserIds(isAuthenticated && authorId !== user?.id);
  const follow = useFollowUser();
  const unfollow = useUnfollowUser();
  const following = ids.data?.userIds?.includes(authorId) ?? false;
  const [pending, setPending] = useState(false);
  if (!authorId || authorId === user?.id) return null;

  async function toggle() {
    if (!isAuthenticated) return router.push(loginUrl);
    setPending(true);
    try {
      await (following ? unfollow : follow).trigger(authorId);
      await refreshReaderData();
    } catch {
      message.error(dict.common.followError);
    } finally {
      setPending(false);
    }
  }

  return (
    <button type="button" aria-pressed={following} onClick={toggle}
      disabled={pending || isSessionLoading || ids.isLoading}
      className="inline-flex min-h-11 shrink-0 cursor-pointer items-center justify-center gap-1.5 rounded-full bg-primary px-3 text-sm font-semibold text-white hover:bg-(--primary-hover) disabled:cursor-wait disabled:opacity-60 aria-pressed:bg-(--surface-card) aria-pressed:text-primary-ink aria-pressed:ring-1 aria-pressed:ring-primary/30 sm:gap-2 sm:px-4">
      {following ? <CheckOutlined aria-hidden /> : <PlusOutlined aria-hidden />}
      {following ? dict.common.following : dict.common.follow}
    </button>
  );
}

const action = "inline-flex size-12 cursor-pointer items-center justify-center rounded-full border border-(--border-subtle) bg-(--surface-card)! text-xl text-text-secondary! shadow-2xs transition-colors hover:border-primary/40 hover:text-primary-ink! disabled:cursor-wait aria-pressed:border-primary aria-pressed:bg-primary! aria-pressed:text-white!";

export function ArticleActions({ postId, loginUrl, large, onResize }: {
  postId: number;
  loginUrl: string;
  large: boolean;
  onResize: () => void;
}) {
  const router = useRouter();
  const { dict } = useLanguage();
  const { message } = App.useApp();
  const { isAuthenticated, isSessionLoading } = useAuthSession();
  const ids = useSavedPostIds(isAuthenticated);
  const save = useSavePost();
  const unsave = useUnsavePost();
  const saved = ids.data?.postIds?.includes(postId) ?? false;
  const [pending, setPending] = useState(false);
  const saveLabel = saved ? dict.common.unsavePost : dict.common.savePost;

  async function toggle() {
    if (!isAuthenticated) return router.push(loginUrl);
    setPending(true);
    try {
      await (saved ? unsave : save).trigger(postId);
      await refreshReaderData();
    } catch {
      message.error(dict.common.savePostError);
    } finally {
      setPending(false);
    }
  }

  async function copyLink() {
    try {
      await copyText(shareUrl({ postId }, window.location.href.split("#")[0]));
      message.success(dict.common.copyLinkSuccess);
    } catch {
      message.error(dict.common.copyLinkError);
    }
  }

  return (
    <div className="flex items-center justify-evenly gap-3 lg:sticky lg:top-28 lg:col-start-1 lg:row-start-1 lg:flex-col">
      <button type="button" className={action} onClick={toggle} aria-label={saveLabel} title={saveLabel}
        aria-pressed={saved} disabled={pending || isSessionLoading || ids.isLoading}>
        <BookmarkIcon filled={saved} className="size-5" />
      </button>
      <a href="#comments" className={action} aria-label={dict.postDetail.comments} title={dict.postDetail.comments}>
        <MessageOutlined aria-hidden />
      </a>
      <button type="button" className={action} aria-label={dict.postDetail.copyLink} title={dict.postDetail.copyLink} onClick={copyLink}>
        <ShareAltOutlined aria-hidden />
      </button>
      <button type="button" className={action} onClick={onResize} aria-label={dict.postDetail.largeText} title={dict.postDetail.largeText} aria-pressed={large}>
        <span className="text-lg font-semibold tracking-tight">Aa</span>
      </button>
    </div>
  );
}
