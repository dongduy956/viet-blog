"use client";

import React from "react";
import Link from "next/link";
import { FireFilled, ArrowRightOutlined } from "@ant-design/icons";
import { usePublicContentOverview } from "@/services/publicContentService";
import { useLanguage } from "@/contexts/LanguageContext";

interface TrendingTagsWidgetProps {
  categorySlug?: string;
  className?: string;
  tagClassName?: string;
  tags?: string[];
  showTitleLink?: boolean;
}

const TAG_COLORS = [
  "bg-purple-50 text-purple-700 hover:bg-purple-100 dark:bg-purple-950/40 dark:text-purple-300",
  "bg-emerald-50 text-emerald-700 hover:bg-emerald-100 dark:bg-emerald-950/40 dark:text-emerald-300",
  "bg-sky-50 text-sky-700 hover:bg-sky-100 dark:bg-sky-950/40 dark:text-sky-300",
  "bg-rose-50 text-rose-600 hover:bg-rose-100 dark:bg-rose-950/40 dark:text-rose-300",
  "bg-amber-50 text-amber-700 hover:bg-amber-100 dark:bg-amber-950/40 dark:text-amber-300",
  "bg-blue-50 text-blue-600 hover:bg-blue-100 dark:bg-blue-950/40 dark:text-blue-300",
  "bg-orange-50 text-orange-700 hover:bg-orange-100 dark:bg-orange-950/40 dark:text-orange-300",
  "bg-teal-50 text-teal-700 hover:bg-teal-100 dark:bg-teal-950/40 dark:text-teal-300",
  "bg-yellow-50 text-yellow-800 hover:bg-yellow-100 dark:bg-yellow-950/40 dark:text-yellow-300",
  "bg-indigo-50 text-indigo-700 hover:bg-indigo-100 dark:bg-indigo-950/40 dark:text-indigo-300",
  "bg-pink-50 text-pink-700 hover:bg-pink-100 dark:bg-pink-950/40 dark:text-pink-300",
  "bg-emerald-50 text-emerald-700 hover:bg-emerald-100 dark:bg-emerald-950/40 dark:text-emerald-300"
];

export const TrendingTagsWidget: React.FC<TrendingTagsWidgetProps> = ({
  categorySlug,
  className = "",
  tagClassName,
  tags,
  showTitleLink = true,
}) => {
  const { dict } = useLanguage();
  const { data } = usePublicContentOverview(categorySlug ? { categorySlug } : undefined);
  const tagNames = tags?.length ? tags : (data?.tags ?? []).filter(tag => tag.postCount > 0).slice(0, 12).map(tag => tag.name);
  const displayTags = tagNames.map((tag, index) => ({
    tag: tag.replace(/^#/, ""), color: TAG_COLORS[index % TAG_COLORS.length],
  }));

  if (categorySlug && !displayTags.length) return null;

  return (
    <div
      className={`bg-white dark:bg-[#131922] rounded-2xl p-5 border border-[#e6e9e7] dark:border-[#1e2836] shadow-2xs ${className}`}
    >
      {/* Header */}
      <div className="flex items-center justify-between pb-3 mb-3 border-b border-[#e6e9e7] dark:border-[#1e2836]">
        <div className="flex items-center gap-2">
          <FireFilled className="text-orange-500 text-base" />
          <h4 className="font-bold text-sm sm:text-base text-slate-900 dark:text-white m-0">
            {dict.widgets.trendingTitle}
          </h4>
        </div>
        {showTitleLink && (
          <Link
            href="/tim-kiem"
            className="text-xs text-slate-500 hover:text-[#235c52] dark:hover:text-[#34d399] flex items-center gap-1 font-medium transition-colors"
          >
            <span>{dict.common.viewAll}</span>
            <ArrowRightOutlined className="text-[10px]" />
          </Link>
        )}
      </div>

      {/* Tags Cloud */}
      <div className="flex flex-wrap gap-2">
        {displayTags.map((item) => (
          <Link
            key={item.tag}
            href={`/tim-kiem?tag=${encodeURIComponent(item.tag)}`}
            className={`px-3 py-1.5 rounded-xl font-medium transition-colors ${tagClassName ?? "text-xs " + item.color}`}
          >
            #{item.tag}
          </Link>
        ))}
      </div>
    </div>
  );
};
