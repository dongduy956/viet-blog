import Link from "next/link";
import { ArrowRightOutlined, ClockCircleOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import type { AdminContentDashboard } from "@/services/dashboardService";
import { DashboardSection, formatCompactNumber } from "./DashboardPrimitives";

export function EditorialStatus({ data, posts, comments }: {
  data: AdminContentDashboard;
  posts: boolean;
  comments: boolean;
}) {
  const { locale } = useLanguage();
  const t = (vi: string, en: string) => locale === "vi" ? vi : en;
  const count = (value = 0) => formatCompactNumber(value, locale);
  const total = (posts ? data.totalPosts : data.totalComments) ?? 0;
  const slices = posts ? [
    { label: t("Đã xuất bản", "Published"), value: data.publishedPosts ?? 0, color: "var(--primary-ink)" },
    { label: t("Bản nháp", "Drafts"), value: data.draftPosts ?? 0, color: "#f5ac4e" },
    { label: t("Lưu trữ", "Archived"), value: data.archivedPosts ?? 0, color: "#94a3b8" },
  ] : [
    { label: t("Đã duyệt", "Approved"), value: data.approvedComments ?? 0, color: "var(--primary-ink)" },
    { label: t("Chờ duyệt", "Pending"), value: data.pendingComments ?? 0, color: "#f5ac4e" },
    { label: t("Spam / từ chối", "Spam / rejected"), value: (data.spamComments ?? 0) + (data.rejectedComments ?? 0), color: "#e77a83" },
  ];
  const ratio = (n: number) => total ? n * 100 / total : 0;
  const first = ratio(slices[0].value);
  const second = first + ratio(slices[1].value);
  const end = second + ratio(slices[2].value);
  const chart = `conic-gradient(${slices[0].color} 0 ${first}%, ${slices[1].color} 0 ${second}%, ${slices[2].color} 0 ${end}%, var(--border-subtle) 0)`;

  return (
    <DashboardSection title={posts ? t("Trạng thái bài viết", "Post status") : t("Trạng thái bình luận", "Comment status")}
      description={t("Tổng số hiện tại", "Current totals")} className="h-full">
      <div className="flex flex-wrap items-center justify-center gap-5 py-2">
        <div className="grid size-32 shrink-0 place-items-center rounded-full" style={{ background: chart }}>
          <div className="flex size-[98px] flex-col items-center justify-center rounded-full bg-(--surface-card)">
            <strong className="text-[22px] font-bold tracking-tight tabular-nums">{count(total)}</strong>
            <span className="text-xs text-text-secondary">{posts ? t("bài viết", "posts") : t("bình luận", "comments")}</span>
          </div>
        </div>
        <ul className="min-w-36 flex-1 space-y-3">
          {slices.map(item => (
            <li key={item.label} className="flex items-center gap-2 text-[13px]">
              <span aria-hidden className="size-2.5 shrink-0 rounded-full" style={{ backgroundColor: item.color }} />
              <span className="text-text-secondary">{item.label}</span>
              <strong title={ratio(item.value).toFixed(1) + "%"} className="ml-auto text-sm tabular-nums">{count(item.value)}</strong>
            </li>
          ))}
        </ul>
      </div>
      {comments && (
        <div className="mt-5 border-t border-(--border-subtle) pt-4">
          <Link href="/admin/comments" className="group flex items-center gap-3 rounded-xl bg-amber-50! p-3 text-amber-900! dark:bg-amber-400/10! dark:text-amber-200!">
            <ClockCircleOutlined aria-hidden className="text-lg" />
            <span className="flex-1">
              <span className="block text-sm font-semibold group-hover:underline">{count(data.pendingComments)} {t("bình luận chờ duyệt", "comments pending")}</span>
              <span className="mt-1 block text-[13px]">{count(data.pendingOver24Hours)} {t("chờ trên 24 giờ", "waiting over 24 hours")}</span>
            </span>
            <ArrowRightOutlined aria-hidden />
          </Link>
          {posts && <p className="mt-3 text-[13px] leading-relaxed text-text-secondary">
            {count(data.approvedComments)} {t("đã duyệt", "approved")} · {count((data.spamComments ?? 0) + (data.rejectedComments ?? 0))} {t("spam hoặc từ chối", "spam or rejected")}
          </p>}
        </div>
      )}
    </DashboardSection>
  );
}
