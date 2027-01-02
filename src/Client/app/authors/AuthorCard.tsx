import { useState } from "react";
import { MediaImage } from "@/components/common/MediaImage";
import Link from "next/link";
import {
  ArrowRightOutlined, CheckOutlined, EyeOutlined, FileTextOutlined,
  LoadingOutlined, PlusOutlined, TeamOutlined,
} from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { AVATAR_PLACEHOLDER, mapPublicAuthor } from "@/libs/publicContent";
import type { PublicUserProfileMessage } from "@/libs/api";
import type { PublicAuthorStatistic } from "@/services/publicContentService";

interface AuthorCardProps {
  profile: PublicUserProfileMessage;
  stats: PublicAuthorStatistic;
  following: boolean;
  canFollow: boolean;
  disabled: boolean;
  onFollow: (id: number) => Promise<void>;
}

export function AuthorCard({ profile, stats, following, canFollow, disabled, onFollow }: AuthorCardProps) {
  const { dict, locale } = useLanguage();
  const [pending, setPending] = useState(false);
  const [failedAvatar, setFailedAvatar] = useState("");
  const author = mapPublicAuthor(profile);
  const label = following ? dict.authors.unfollow : dict.common.follow;
  const url = `/authors/${encodeURIComponent(author.username || author.id)}`;

  return (
    <article className="group relative flex min-w-0 flex-col rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-5 shadow-2xs transition-[border-color,box-shadow] hover:border-primary/40 hover:shadow-md xl:p-6">
      <div className="flex min-w-0 items-center gap-4">
        <MediaImage width={68} height={68} alt=""
          src={failedAvatar === author.avatar ? AVATAR_PLACEHOLDER : author.avatar}
          onError={() => setFailedAvatar(author.avatar)}
          className="size-16 shrink-0 rounded-full bg-(--primary-light) object-cover ring-4 ring-(--primary-light) xl:size-[68px]" />
        <div className="min-w-0">
          <h3 className="text-xl leading-snug font-bold tracking-tight transition-colors group-hover:text-primary-ink">
            <Link href={url} className="line-clamp-2 wrap-anywhere text-inherit! after:absolute after:inset-0 after:rounded-2xl focus-visible:outline-none focus-visible:after:ring-2 focus-visible:after:ring-primary-ink">
              {author.name}
            </Link>
          </h3>
          {author.username && <p className="mt-1 truncate text-sm text-text-secondary">@{author.username}</p>}
        </div>
      </div>
      {author.bio && <p className="mt-4 line-clamp-2 text-sm leading-relaxed wrap-anywhere text-text-secondary">{author.bio}</p>}
      <div className="mt-auto pt-5">
        <dl className="flex flex-wrap justify-between gap-2 text-[13px] text-text-secondary">
          {[
            { Icon: FileTextOutlined, value: stats.postCount, label: dict.common.posts },
            { Icon: EyeOutlined, value: stats.viewCount, label: dict.common.views },
            { Icon: TeamOutlined, value: profile.followerCount, label: dict.common.followers },
          ].map(({ Icon, value, label }) => (
            <div key={label} className="flex flex-col-reverse gap-0.5">
              <dt>{label}</dt>
              <dd className="flex items-center gap-1.5 text-[15px] font-bold text-foreground tabular-nums">
                <Icon aria-hidden className="text-sm text-primary-ink" />{(value ?? 0).toLocaleString(locale)}
              </dd>
            </div>
          ))}
        </dl>
        <div className="mt-4 flex flex-wrap items-center justify-between gap-2 border-t border-(--border-subtle) pt-3">
          <span aria-hidden className="inline-flex min-h-11 items-center gap-2 text-sm font-semibold text-primary-ink group-hover:underline">
            {dict.authors.viewProfile}<ArrowRightOutlined className="text-xs" />
          </span>
          {canFollow && (
            <button type="button" disabled={disabled || pending} title={label}
              aria-pressed={following} aria-label={`${label} · ${author.name}`}
              onClick={async () => {
                setPending(true);
                try { await onFollow(author.numericId); } finally { setPending(false); }
              }}
              className="relative inline-flex min-h-11 cursor-pointer items-center justify-center gap-2 rounded-full border border-primary/20 bg-(--primary-light) px-4 text-sm font-semibold text-primary-ink transition-colors hover:border-primary/60 disabled:cursor-wait disabled:opacity-60 aria-pressed:border-primary aria-pressed:bg-primary aria-pressed:text-white">
              {pending ? <LoadingOutlined aria-hidden /> : following ? <CheckOutlined aria-hidden /> : <PlusOutlined aria-hidden />}
              {following ? dict.common.following : dict.common.follow}
            </button>
          )}
        </div>
      </div>
    </article>
  );
}
