"use client";

import { useRef, useState } from "react";
import Link from "next/link";
import {
  ArrowRightOutlined, BookOutlined, CloseOutlined, DownOutlined, FlagOutlined,
  MailOutlined, MessageOutlined, SearchOutlined, UserOutlined,
} from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { PublicHeader } from "@/components/public/PublicHeader";
import { PublicFooter } from "@/components/public/PublicFooter";
import { useSiteSettings } from "@/services/settingsService";

const questions = [
  {
    id: "account",
    Icon: UserOutlined,
    vi: { question: "Tôi có cần tài khoản để đọc bài viết không?", answer: "Không. Bài viết đã xuất bản, danh mục, tác giả và tìm kiếm đều có thể truy cập công khai. Bạn chỉ cần đăng nhập khi muốn lưu bài, theo dõi tác giả hoặc bình luận." },
    en: { question: "Do I need an account to read articles?", answer: "No. Published articles, categories, authors, and search are open to everyone. You only need an account to save articles, follow authors, or post comments." },
  },
  {
    id: "library",
    Icon: BookOutlined,
    vi: { question: "Bài đã lưu và lịch sử đọc nằm ở đâu?", answer: "Sau khi đăng nhập, mở mục “Bài viết của tôi (Đã lưu)” trong menu tài khoản. Tại đây bạn có thể xem bài đã lưu, lịch sử đọc và các tác giả đang theo dõi." },
    en: { question: "Where can I find saved articles and reading history?", answer: "After signing in, open “My Saved Posts” from your profile menu to view saved articles, reading history, and followed authors." },
  },
  {
    id: "comments",
    Icon: MessageOutlined,
    vi: { question: "Tại sao tôi chưa thấy bình luận vừa gửi?", answer: "Bình luận được gửi lên ngay sau khi bạn xác nhận. Tùy quy định kiểm duyệt, một số bình luận có thể cần được duyệt trước khi hiển thị công khai. Khi đó bạn vẫn thấy bình luận của mình với nhãn chờ duyệt." },
    en: { question: "Why is my comment not visible yet?", answer: "Your comment is submitted immediately after confirmation. Depending on moderation settings, comments may require review before appearing publicly. You still see your own comment, marked as waiting." },
  },
  {
    id: "newsletter",
    Icon: MailOutlined,
    vi: { question: "Đăng ký bản tin có tạo tài khoản không?", answer: "Không. Đăng ký bản tin chỉ lưu địa chỉ email của bạn và độc lập với tài khoản thành viên. Bạn bắt đầu nhận bản tin sau khi bấm liên kết trong email xác nhận. Mỗi bản tin đều có liên kết để ngừng nhận." },
    en: { question: "Does subscribing to the newsletter create an account?", answer: "No. Newsletter subscriptions only store your email and stay separate from reader accounts. You start receiving it after you follow the link in the confirmation email. Every newsletter has a link to unsubscribe." },
  },
  {
    id: "report",
    Icon: FlagOutlined,
    vi: { question: "Tôi cần báo lỗi hoặc nội dung không phù hợp thế nào?", answer: "Gửi email tới {contactEmail} và kèm đường dẫn bài viết, ảnh chụp màn hình (nếu có) cùng mô tả ngắn về vấn đề." },
    en: { question: "How do I report a problem or inappropriate content?", answer: "Email {contactEmail} with the page link, screenshots if helpful, and a brief note describing the issue." },
  },
];

function normalize(value: string) {
  return value.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase().replace(/đ/g, "d").trim().replace(/\s+/g, " ");
}

export function HelpCenter() {
  const { locale, dict } = useLanguage();
  const { siteName, contactEmail } = useSiteSettings();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const input = useRef<HTMLInputElement>(null);
  const [query, setQuery] = useState("");
  const term = normalize(query);
  const entries = questions.filter(item => normalize(item[locale].question + " " + item[locale].answer.replace("{contactEmail}", contactEmail)).includes(term));
  const searchLabel = t("Tìm trong câu hỏi và câu trả lời", "Search questions and answers");
  const resetLabel = t("Xóa tìm kiếm", "Clear search");

  function clear() {
    setQuery("");
    input.current?.focus();
  }

  return (
    <div className="flex min-h-screen flex-col bg-background text-foreground">
      <PublicHeader />
      <main className="mx-auto w-full min-w-0 max-w-7xl flex-1 space-y-6 px-4 pt-5 pb-14 sm:space-y-8 sm:px-6 sm:pt-8">
        <header className="relative isolate overflow-hidden rounded-3xl border border-primary/10 bg-(--primary-light) px-5 py-7 sm:px-8 sm:py-9 lg:px-10 dark:bg-[#142b2b]">
          <div aria-hidden className="absolute inset-y-0 right-3 -z-10 hidden w-[42%] bg-[url('/images/authors-desk.svg')] bg-contain bg-center bg-no-repeat md:block lg:right-7 dark:brightness-90" />
          <div className="max-w-xl md:w-[56%]">
            <h1 className="text-[28px] leading-tight font-bold tracking-tight text-balance text-[#153f38] max-[360px]:text-2xl sm:text-4xl xl:text-[40px] dark:text-white">{dict.contactPage.faqTitle}</h1>
            <p className="mt-3 text-[15px] leading-relaxed wrap-anywhere text-text-secondary sm:text-base dark:text-slate-300">
              {t("Tìm hiểu về tài khoản, bài viết đã lưu và cách sử dụng", "Get help with your account, saved articles and reading on")} {siteName}.
            </p>
            <div role="search" className="mt-5 flex min-h-13 items-center gap-3 rounded-2xl border border-primary/15 bg-(--surface-card) pr-1 pl-4 shadow-2xs focus-within:border-primary-ink focus-within:ring-2 focus-within:ring-primary/20">
              <SearchOutlined aria-hidden className="text-lg text-primary-ink" />
              <input ref={input} value={query} onChange={e => setQuery(e.target.value)}
                onKeyDown={e => { if (e.key === "Escape") clear(); }} aria-label={searchLabel}
                placeholder={t("Tìm câu hỏi…", "Search questions…")}
                className="min-w-0 flex-1 bg-transparent py-3 text-base outline-none placeholder:text-text-secondary" />
              {query && <button type="button" aria-label={resetLabel} onClick={clear}
                className="grid size-11 cursor-pointer place-items-center rounded-xl text-text-secondary hover:bg-(--surface-muted)"><CloseOutlined aria-hidden /></button>}
            </div>
          </div>
        </header>

        <div className="grid grid-cols-1 items-start gap-6 lg:grid-cols-[minmax(0,1fr)_31%] xl:gap-8">
          <section className="min-w-0 space-y-3">
            <h2 className="sr-only" aria-live="polite">{entries.length} {t("câu hỏi", "questions")}</h2>
            {entries.map(({ id, Icon, ...translations }) => {
              const { question, answer } = translations[locale];
              const [before, after] = answer.split("{contactEmail}");
              return (
                <details key={id} className="group overflow-hidden rounded-2xl border border-(--border-subtle) bg-(--surface-card) shadow-2xs transition-colors open:border-primary/35 hover:border-primary/40">
                  <summary className="flex min-h-16 cursor-pointer list-none items-center gap-3 px-4 py-4 text-[15px] leading-snug font-semibold group-open:text-primary-ink focus-visible:outline-2 focus-visible:-outline-offset-4 focus-visible:outline-primary-ink sm:gap-4 sm:px-6 sm:text-[17px] [&::-webkit-details-marker]:hidden">
                    <span className="grid size-10 shrink-0 place-items-center rounded-xl bg-(--primary-light) text-lg text-primary-ink"><Icon aria-hidden /></span>
                    <span className="flex-1">{question}</span>
                    <DownOutlined aria-hidden className="shrink-0 text-[13px] text-primary-ink group-open:rotate-180 motion-safe:transition-transform" />
                  </summary>
                  <div className="px-4 pb-5 text-[15px] leading-relaxed wrap-anywhere text-text-secondary sm:pr-12 sm:pb-6 sm:pl-20 sm:text-base">
                    <p>{before}{after !== undefined && <><a className="font-semibold text-primary-ink! hover:underline" href={`mailto:${contactEmail}`}>{contactEmail}</a>{after}</>}</p>
                    {id === "library" && <Link href="/bai-viet-cua-toi" className="mt-2 inline-flex min-h-11 items-center gap-2 text-sm font-semibold text-primary-ink! hover:underline">
                      {t("Mở bài viết của tôi", "Open my articles")}<ArrowRightOutlined aria-hidden />
                    </Link>}
                  </div>
                </details>
              );
            })}
            {!entries.length && (
              <div className="rounded-2xl border border-(--border-subtle) bg-(--surface-card) px-5 py-12 text-center">
                <p role="status" className="font-semibold">{t("Không tìm thấy câu hỏi phù hợp.", "No matching questions found.")}</p>
                <button type="button" onClick={clear} className="mt-3 min-h-11 cursor-pointer font-semibold text-primary-ink hover:underline">{resetLabel}</button>
              </div>
            )}
          </section>

          <aside className="rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-6 shadow-2xs xl:p-7">
            <div aria-hidden className="mx-auto mb-4 h-32 bg-[url('/images/contact-letter.svg')] bg-contain bg-center bg-no-repeat dark:brightness-90" />
            <h2 className="text-xl font-bold tracking-tight">{t("Bạn vẫn cần trợ giúp?", "Still need help?")}</h2>
            <p className="mt-2 text-[15px] leading-relaxed text-text-secondary">{t("Gửi câu hỏi hoặc báo lỗi cho nhóm phụ trách. Hãy kèm đường dẫn liên quan nếu có.", "Send a question or report an issue to the right team. Include a link if you have one.")}</p>
            <Link href="/lien-he" className="mt-5 inline-flex min-h-12 w-full items-center justify-center gap-2 rounded-xl bg-primary! px-4 text-sm font-semibold text-white! hover:bg-(--primary-hover)!">
              {t("Liên hệ hỗ trợ", "Contact support")}<ArrowRightOutlined aria-hidden />
            </Link>
          </aside>
        </div>
      </main>
      <PublicFooter />
    </div>
  );
}
