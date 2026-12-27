"use client";

import { Suspense } from "react";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { ArrowRightOutlined, FireFilled } from "@ant-design/icons";
import { PublicHeader } from "@/components/public/PublicHeader";
import { PublicFooter } from "@/components/public/PublicFooter";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { ArticleCard, ViewAll } from "@/components/public/HomeStories";
import { BookmarkIcon } from "@/components/common/BookmarkIcon";
import { useAuthSession } from "@/hooks/useAuthSession";
import { usePublicPostViews } from "@/hooks/usePublicPostViews";
import { useLanguage } from "@/contexts/LanguageContext";
import { usePosts } from "@/services/postService";
import { ReaderLibrary } from "./ReaderLibrary";

function Welcome({ loginUrl }: { loginUrl: string }) {
  const { dict } = useLanguage();
  const popular = usePosts({ limit: 3, sortBy: "popular" });
  const posts = usePublicPostViews(popular.data?.posts);

  return (
    <>
      <header className="relative isolate overflow-hidden rounded-3xl border border-primary/10 bg-(--primary-light) px-5 py-6 sm:p-8 lg:px-12 lg:py-10 dark:bg-[#142b2b]">
        <div aria-hidden className="absolute inset-y-0 right-0 -z-10 hidden w-[47%] bg-[url('/images/reading-corner.svg')] bg-contain bg-center bg-no-repeat md:block lg:right-6 dark:opacity-90" />
        <div className="md:w-[53%]">
          <div className="mb-3 inline-flex items-center gap-2 text-[13px] font-semibold text-primary-ink">
            <BookmarkIcon />{dict.myPosts.library}
          </div>
          <h1 className="text-[28px] leading-tight font-bold tracking-tight text-[#153f38] sm:text-4xl xl:text-[40px] dark:text-white">{dict.myPosts.title}</h1>
          <p className="mt-3 max-w-lg text-[15px] leading-relaxed text-text-secondary sm:text-base">{dict.myPosts.loginPromptDesc}</p>
          <div className="mt-5 flex flex-wrap items-center gap-x-5 gap-y-2 sm:mt-6">
            <Link href={loginUrl} className="inline-flex min-h-12 items-center justify-center gap-2 rounded-full bg-primary! px-6 text-sm font-semibold text-white! hover:bg-(--primary-hover)!">
              {dict.myPosts.loginBtn}<ArrowRightOutlined aria-hidden />
            </Link>
            <Link href="/posts" className="inline-flex min-h-11 items-center text-sm font-semibold text-primary-ink! hover:underline">{dict.myPosts.explorePosts}</Link>
          </div>
        </div>
      </header>
      <PublicRequestState loading={popular.isLoading} error={popular.error} onRetry={() => void popular.mutate().catch(() => undefined)} />
      {posts.length > 0 && (
        <section className="space-y-4">
          <div className="flex items-center justify-between gap-2">
            <h2 className="flex items-center gap-2.5 text-xl font-bold tracking-tight sm:text-2xl"><FireFilled aria-hidden className="text-orange-500!" />{dict.home.mostRead}</h2>
            <ViewAll href="/posts?sort=popular" />
          </div>
          <div className="grid grid-cols-1 gap-5 sm:grid-cols-2 lg:grid-cols-3 xl:gap-6">
            {posts.map(post => <ArticleCard key={post.id} post={post} saved={false} onSave={async () => window.location.assign(loginUrl)} />)}
          </div>
        </section>
      )}
    </>
  );
}

function LibraryPage() {
  const { isAuthenticated, isSessionLoading, user } = useAuthSession();
  const params = useSearchParams();
  const tab = params.get("tab");
  const active = tab === "history" || tab === "following" ? tab : "saved";
  const category = active === "following" ? "" : params.get("category") || "";
  const returnUrl = "/bai-viet-cua-toi" + (params.size ? "?" + params : "");

  if (isSessionLoading) return <PublicRequestState loading />;
  if (!isAuthenticated) return <Welcome loginUrl={`/login?returnUrl=${encodeURIComponent(returnUrl)}`} />;
  return <ReaderLibrary key={user?.id} tab={active} category={category} />;
}

export default function MySavedPostsPage() {
  return (
    <div className="flex min-h-screen flex-col bg-background text-foreground">
      <PublicHeader />
      <main className="mx-auto w-full min-w-0 max-w-7xl flex-1 space-y-6 px-4 py-5 sm:space-y-8 sm:px-6 sm:py-8">
        <Suspense fallback={<PublicRequestState loading />}><LibraryPage /></Suspense>
      </main>
      <PublicFooter />
    </div>
  );
}
