"use client";

import React from "react";
import Link from "next/link";
import { MediaImage } from "@/components/common/MediaImage";
import { useRouter } from "next/navigation";
import {
  TeamOutlined,
  ArrowRightOutlined,
  CheckOutlined,
  PlusOutlined,
} from "@ant-design/icons";
import { message } from "antd";
import { mapPublicAuthor } from "@/libs/publicContent";
import { useAuthSession } from "@/hooks/useAuthSession";
import { usePublicContentOverview } from "@/services/publicContentService";
import {
  usePublicAuthorProfiles,
  useFollowingUserIds,
  useFollowUser,
  useUnfollowUser,
} from "@/services/userService";
import { useLanguage } from "@/contexts/LanguageContext";

interface FeaturedAuthorsWidgetProps {
  categorySlug?: string;
  className?: string;
  title?: string;
  showTitleLink?: boolean;
  limit?: number;
}

export const FeaturedAuthorsWidget: React.FC<FeaturedAuthorsWidgetProps> = ({
  categorySlug,
  className = "",
  title,
  showTitleLink = true,
  limit = 5,
}) => {
  const router = useRouter();
  const { dict } = useLanguage();
  const displayTitle = title || dict.widgets.featuredAuthorsTitle;
  const { isAuthenticated } = useAuthSession();
  const { data: overview } = usePublicContentOverview(categorySlug ? { categorySlug } : undefined);
  const authorIds = (overview?.authors ?? []).slice(0, limit).map(author => author.authorId);
  const { data: profiles } = usePublicAuthorProfiles(authorIds);
  const { data: followingData, mutate: mutateFollowing } = useFollowingUserIds(isAuthenticated);
  const { trigger: followUser } = useFollowUser();
  const { trigger: unfollowUser } = useUnfollowUser();

  const followingIds = new Set(followingData?.userIds ?? []);
  const authorsList = authorIds.flatMap(id => {
    const profile = profiles?.find(author => author.id === id);
    return profile ? [mapPublicAuthor(profile)] : [];
  });
  const toggleFollow = async (_authorId: string, numericId: number, event: React.MouseEvent) => {
    event.preventDefault();
    if (!isAuthenticated) { router.push("/login?returnUrl=" + encodeURIComponent(window.location.pathname + window.location.search)); return; }
    try {
      if (followingIds.has(numericId)) await unfollowUser(numericId); else await followUser(numericId);
      await mutateFollowing();
    } catch { message.error(dict.common.followError); }
  };

  if (categorySlug && !authorIds.length) return null;

  return (
    <div
      className={`min-w-0 bg-white dark:bg-[#131922] rounded-2xl p-5 border border-[#e6e9e7] dark:border-[#1e2836] shadow-2xs ${className}`}
    >
      {/* Header */}
      <div className="flex items-center justify-between pb-3 mb-3.5 border-b border-[#e6e9e7] dark:border-[#1e2836]">
        <div className="flex items-center gap-2">
          <TeamOutlined className="text-[#235c52] dark:text-[#34d399] text-base" />
          <h4 className="font-bold text-sm sm:text-base text-slate-900 dark:text-white m-0">
            {displayTitle}
          </h4>
        </div>
        {showTitleLink && (
          <Link
            href="/authors"
            className="text-xs text-slate-500 hover:text-[#235c52] dark:hover:text-[#34d399] flex items-center gap-1 font-medium transition-colors"
          >
            <span>{dict.common.viewAll}</span>
            <ArrowRightOutlined className="text-[10px]" />
          </Link>
        )}
      </div>

      {/* Authors list */}
      <div className="space-y-3.5">
        {authorsList.map((author) => {
          const isFollowing = followingIds.has(author.numericId);

          return (
            <div
              key={author.id}
              className="flex items-center justify-between gap-3 group"
            >
              <Link
                href={`/authors/${author.username || author.id}`}
                className="flex items-center gap-3 min-w-0 flex-1 no-underline"
              >
                <div className="relative w-10 h-10 rounded-full overflow-hidden flex-shrink-0 border border-slate-200 dark:border-[#1e2836]">
                  <MediaImage
                    src={author.avatar}
                    alt={author.name}
                    fill
                    sizes="40px"
                    className="object-cover group-hover:scale-105 transition-transform"
                  />
                </div>
                <div className="min-w-0 flex-1">
                  <div className="flex items-center gap-1.5">
                    <span className="text-sm font-semibold text-foreground group-hover:text-primary-ink transition-colors truncate">
                      {author.name}
                    </span>
                    {author.isVerified && (
                      <span className="w-3.5 h-3.5 rounded-full bg-[#235c52] text-white flex items-center justify-center text-[8px]">
                        ✓
                      </span>
                    )}
                  </div>
                  <p className="text-xs text-text-secondary truncate m-0 mt-0.5">
                    {author.topics || dict.home.authorRole}
                  </p>
                </div>
              </Link>

              <button
                type="button"
                aria-pressed={isFollowing}
                aria-label={`${isFollowing ? dict.common.following : dict.common.follow} · ${author.name}`}
                onClick={(e) => toggleFollow(author.id, author.numericId, e)}
                className={`min-h-9 px-3 py-1 rounded-full text-xs font-medium transition-colors flex-shrink-0 cursor-pointer ${
                  isFollowing
                    ? "bg-slate-100 text-slate-600 dark:bg-[#17202c] dark:text-slate-300 hover:bg-slate-200 dark:hover:bg-[#1a2330]"
                    : "bg-slate-50 text-slate-700 border border-slate-200 hover:border-[#235c52] hover:text-[#235c52] dark:bg-[#17202c] dark:text-slate-200 dark:border-[#1e2836] dark:hover:border-[#34d399]"
                }`}
              >
                {isFollowing ? (
                  <span className="flex items-center gap-1">
                    <CheckOutlined /> {dict.common.following}
                  </span>
                ) : (
                  <span className="flex items-center gap-1">
                    <PlusOutlined /> {dict.common.follow}
                  </span>
                )}
              </button>
            </div>
          );
        })}
      </div>
    </div>
  );
};
