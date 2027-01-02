import { useState } from "react";
import { MediaImage } from "@/components/common/MediaImage";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { App } from "antd";
import {
  CheckOutlined, EyeOutlined, FileTextOutlined, HomeOutlined, LinkOutlined,
  LoadingOutlined, PlusOutlined, RightOutlined, TeamOutlined,
} from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { useAuthSession } from "@/hooks/useAuthSession";
import type { PublicUserProfileMessage } from "@/libs/api";
import { AVATAR_PLACEHOLDER } from "@/libs/publicContent";
import { copyText, shareUrl } from "@/libs/shareLink";
import { useFollowingUserIds, useFollowUser, useUnfollowUser } from "@/services/userService";
import type { PublicContentOverview } from "@/services/publicContentService";

export function Portrait({ src, large = false }: { src?: string | null; large?: boolean }) {
  const [failed, setFailed] = useState("");
  const size = large ? 144 : 48;
  return (
    <MediaImage width={size} height={size} alt="" loading={large ? "eager" : "lazy"}
      src={!src || failed === src ? AVATAR_PLACEHOLDER : src} onError={() => setFailed(src || "")}
      className={`shrink-0 rounded-full bg-(--surface-card) object-cover ${large ? "size-20 shadow-md ring-4 ring-white sm:size-28 lg:size-36 dark:ring-slate-700" : "size-11"}`} />
  );
}

export function FollowButton({ author, compact = false, onChange }: { author: PublicUserProfileMessage; compact?: boolean; onChange?: () => void }) {
  const { dict } = useLanguage();
  const { message } = App.useApp();
  const { user, isAuthenticated, isSessionLoading } = useAuthSession();
  const router = useRouter();
  const ids = useFollowingUserIds(isAuthenticated);
  const follow = useFollowUser();
  const unfollow = useUnfollowUser();
  const [pending, setPending] = useState(false);
  if (user?.id === author.id) return null;
  const following = isAuthenticated && !!ids.data?.userIds?.includes(author.id);
  const label = following ? dict.authors.unfollow : dict.common.follow;

  async function toggle() {
    if (!isAuthenticated) {
      router.push("/login?returnUrl=" + encodeURIComponent(window.location.pathname + window.location.search));
      return;
    }
    setPending(true);
    try {
      const result = await (following ? unfollow : follow).trigger(author.id);
      if (!result.success) throw new Error();
      await ids.mutate(current => {
        const next = new Set(current?.userIds ?? []);
        if (following) next.delete(author.id);
        else next.add(author.id);
        return { userIds: [...next] };
      }, { revalidate: false });
      onChange?.();
    } catch {
      message.error(dict.common.followError);
    } finally {
      setPending(false);
    }
  }

  return (
    <button type="button" aria-pressed={following} aria-label={label + " · " + (author.displayName || author.username)}
      title={label} disabled={pending || isSessionLoading || ids.isLoading} onClick={toggle}
      className={`inline-flex min-h-11 shrink-0 cursor-pointer items-center justify-center gap-2 rounded-full border text-sm font-semibold transition-colors disabled:cursor-wait disabled:opacity-60 ${!compact
        ? "border-transparent bg-primary px-5 max-sm:flex-1 text-white hover:bg-(--primary-hover) aria-pressed:border-primary/20 aria-pressed:bg-(--surface-card) aria-pressed:text-primary-ink"
        : "size-11 border-primary/15 bg-(--primary-light) text-primary-ink hover:border-primary/50 aria-pressed:bg-primary aria-pressed:text-white"}`}>
      {pending ? <LoadingOutlined aria-hidden /> : following ? <CheckOutlined aria-hidden /> : <PlusOutlined aria-hidden />}
      {!compact && (following ? dict.common.following : dict.common.follow)}
    </button>
  );
}

export function AuthorProfile({ author, overview, refresh }: {
  author: PublicUserProfileMessage;
  overview?: PublicContentOverview;
  refresh: () => void;
}) {
  const { dict, locale } = useLanguage();
  const { message } = App.useApp();
  const name = author.displayName || author.username;
  const stats = [
    { Icon: FileTextOutlined, value: overview ? overview.totalPosts ?? 0 : undefined, label: dict.common.posts },
    { Icon: EyeOutlined, value: overview ? overview.totalViews ?? 0 : undefined, label: dict.common.views },
    { Icon: TeamOutlined, value: author.followerCount ?? 0, label: dict.common.followers },
  ];

  async function copyProfile() {
    try {
      await copyText(shareUrl({ authorId: author.id }, window.location.origin + window.location.pathname));
      message.success(dict.authors.profileCopied);
    } catch {
      message.error(dict.common.copyLinkError);
    }
  }

  return (
    <>
      <nav aria-label={dict.nav.authors} className="flex items-center gap-2 py-2 text-[13px] font-medium text-text-secondary sm:gap-3 sm:py-3 sm:text-sm">
        <Link href="/" aria-label={dict.nav.home} className="inline-flex min-h-11 shrink-0 items-center gap-2 text-text-secondary! hover:text-primary-ink!">
          <HomeOutlined aria-hidden /><span className="hidden sm:inline">{dict.nav.home}</span>
        </Link>
        <RightOutlined aria-hidden className="text-[10px] opacity-60" />
        <Link href="/authors" className="inline-flex min-h-11 shrink-0 items-center text-text-secondary! hover:text-primary-ink!">{dict.nav.authors}</Link>
        <RightOutlined aria-hidden className="text-[10px] opacity-60" />
        <span aria-current="page" className="truncate text-primary-ink">{name}</span>
      </nav>

      <header className="relative isolate grid grid-cols-[auto_minmax(0,1fr)] items-center gap-x-4 gap-y-4 overflow-hidden rounded-3xl border border-primary/10 bg-(--primary-light) px-5 py-6 sm:gap-x-7 sm:px-8 sm:py-8 lg:grid-cols-[auto_minmax(0,1fr)_auto] lg:gap-x-9 lg:px-10 lg:py-10 dark:bg-[#142b2b]">
        <div aria-hidden className="absolute inset-y-0 right-0 -z-10 hidden w-[45%] bg-[url('/images/search-landscape.svg')] bg-cover bg-right mask-l-from-25% mask-l-to-95% sm:block sm:opacity-35 lg:opacity-100 dark:opacity-40" />
        <div className="sm:row-span-3">
          <Portrait large src={author.avatarUrl} />
        </div>
        <div className="min-w-0">
          <h1 className="text-2xl leading-tight font-bold tracking-tight wrap-anywhere text-[#153f38] sm:text-[32px] xl:text-4xl dark:text-white">{name}</h1>
          {author.username && <p className="mt-1 text-sm font-medium wrap-anywhere text-primary-ink sm:text-[15px]">@{author.username}</p>}
        </div>
        <p className="col-span-full line-clamp-3 max-w-xl text-[15px] leading-relaxed wrap-anywhere text-text-secondary sm:col-span-1 sm:col-start-2 sm:text-base dark:text-slate-300">
          {author.bio || dict.authors.noBio}
        </p>
        <ul className="col-span-full grid grid-cols-[1fr_1fr_1.5fr] gap-x-1 gap-y-2 text-[13px] text-text-secondary sm:col-span-1 sm:col-start-2 sm:flex sm:flex-wrap sm:gap-x-5 sm:text-sm xl:gap-x-7 dark:text-slate-300">
          {stats.map(({ Icon, value, label }) => (
            <li key={label} className="flex min-w-0 flex-col items-center gap-0.5 text-center wrap-anywhere sm:flex-row sm:gap-1.5">
              <Icon aria-hidden className="text-base text-primary-ink max-sm:hidden!" />
              <strong className="text-lg text-foreground tabular-nums sm:text-base">{value?.toLocaleString(locale) ?? "–"}</strong>
              {label}
            </li>
          ))}
        </ul>
        <div className="col-span-full flex items-center gap-2.5 sm:col-start-2 lg:col-start-3 lg:row-span-3 lg:row-start-1">
          <FollowButton author={author} onChange={refresh} />
          <button type="button" onClick={copyProfile} aria-label={dict.authors.copyProfile} title={dict.authors.copyProfile}
            className="grid size-11 cursor-pointer place-items-center rounded-full border border-primary/15 bg-(--surface-card) text-lg text-primary-ink shadow-2xs hover:border-primary-ink">
            <LinkOutlined aria-hidden />
          </button>
        </div>
      </header>
    </>
  );
}
