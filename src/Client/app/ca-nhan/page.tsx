"use client";

import { useState } from "react";
import Link from "next/link";
import { MediaImage } from "@/components/common/MediaImage";
import {
  ArrowRightOutlined, BookOutlined, CalendarOutlined, CameraOutlined,
  DashboardOutlined, EditOutlined, HistoryOutlined, MailOutlined,
  RightOutlined, SafetyCertificateOutlined, TeamOutlined, UserOutlined,
} from "@ant-design/icons";
import { useSiteSettings } from "@/services/settingsService";
import { useLanguage } from "@/contexts/LanguageContext";
import { useAuthSession } from "@/hooks/useAuthSession";
import { usePublicAuthor, useFollowingUserIds } from "@/services/userService";
import { useReaderDashboard } from "@/services/publicContentService";
import { getInitials, AVATAR_PLACEHOLDER } from "@/libs/publicContent";
import type { CurrentUserProfile } from "@/libs/api";
import { PublicHeader } from "@/components/public/PublicHeader";
import { PublicFooter } from "@/components/public/PublicFooter";
import { PublicRequestState } from "@/components/public/PublicRequestState";
import { ReadingReport } from "@/components/public/ReadingReport";
import { TelegramConnectionCard } from "@/components/telegram/TelegramConnectionCard";
import { ProfileFeed } from "./ProfileFeed";

const action = "inline-flex min-h-11 items-center justify-center gap-2 rounded-full bg-primary! px-5 text-sm font-semibold text-white! transition-colors hover:bg-(--primary-hover)!";
const banner = "relative isolate overflow-hidden bg-(--primary-light) dark:bg-[#142b2b]";

function Landscape({ behindAvatar = false }: { behindAvatar?: boolean }) {
  const layout = behindAvatar
    ? "max-sm:inset-x-0 max-sm:top-0 max-sm:h-32 max-sm:[mask-image:linear-gradient(to_bottom,#000_20%,transparent)] sm:max-md:hidden md:w-[34%] lg:w-[42%] xl:w-[46%]"
    : "hidden w-[48%] md:block";
  return <div aria-hidden className={`absolute right-0 -z-10 bg-[url('/images/search-landscape.svg')] bg-cover bg-center md:inset-y-0 md:[mask-image:linear-gradient(to_right,transparent,#000_42%)] dark:opacity-75 ${layout}`} />;
}

function GuestProfile() {
  const { dict } = useLanguage();
  const { registrationEnabled } = useSiteSettings();
  return (
    <>
      <header className={`${banner} rounded-3xl border border-primary/10 px-6 py-8 sm:p-10 lg:px-12 lg:py-12`}>
        <Landscape />
        <div className="md:w-[54%]">
          <p className="mb-3 flex items-center gap-2 text-sm font-semibold text-primary-ink"><UserOutlined aria-hidden />{dict.nav.profile}</p>
          <h1 className="text-3xl leading-tight font-bold tracking-tight text-[#153f38] sm:text-4xl xl:text-[42px] dark:text-white">{dict.profile.guestTitle}</h1>
          <p className="mt-3 max-w-lg text-[15px] leading-relaxed text-text-secondary sm:text-base">{dict.profile.guestDescription}</p>
          <div className="mt-6 flex flex-wrap items-center gap-x-3 gap-y-2 sm:gap-x-5">
            <Link href="/login?returnUrl=%2Fca-nhan" className={action}>{dict.myPosts.loginBtn}<ArrowRightOutlined aria-hidden /></Link>
            {registrationEnabled && <Link href="/login?tab=register&returnUrl=%2Fca-nhan" className="inline-flex min-h-11 items-center text-sm font-semibold text-primary-ink! hover:underline">{dict.nav.register}</Link>}
          </div>
        </div>
      </header>
      <ProfileFeed />
    </>
  );
}

function Identity({ user }: { user: CurrentUserProfile }) {
  const { dict, locale } = useLanguage();
  const [failed, setFailed] = useState("");
  const profile = usePublicAuthor(user.id);
  const name = user.displayName || user.username;
  const joined = new Date(user.createdAt);
  const avatar = user.avatarUrl;
  const admin = user.roles?.some(role => /admin/i.test(role.name));

  return (
    <div className={`${banner} flex flex-col items-center gap-5 p-6 text-center sm:flex-row sm:gap-7 sm:p-8 sm:text-left lg:px-10`}>
      <Landscape behindAvatar />
      <Link href="/ca-nhan/edit" aria-label={dict.profile.changeAvatar} className="group relative grid size-24 shrink-0 place-items-center rounded-full bg-primary! text-3xl font-semibold text-white! shadow-sm ring-4 ring-(--surface-card) sm:size-28">
        {avatar && avatar !== AVATAR_PLACEHOLDER && failed !== avatar
          ? <MediaImage alt="" src={avatar} width={112} height={112} loading="eager" onError={() => setFailed(avatar)} className="size-full rounded-full object-cover" />
          : getInitials(name)}
        <span className="absolute right-0 bottom-0 grid size-9 place-items-center rounded-full bg-(--surface-card) text-base text-primary-ink shadow-sm group-hover:bg-(--surface-muted)"><CameraOutlined aria-hidden /></span>
      </Link>
      <div className="min-w-0 space-y-3 wrap-anywhere md:w-[48%] lg:w-[46%]">
        <div>
          <h1 className="text-[26px] leading-tight font-bold tracking-tight text-[#153f38] sm:text-[32px] dark:text-white">{name}</h1>
          <div className="mt-1 flex flex-wrap items-center justify-center gap-x-2 text-sm text-text-secondary sm:justify-start">
            <span className="font-medium text-primary-ink">@{user.username}</span>
            {profile.data && <><span aria-hidden>·</span><span>{(profile.data.followerCount ?? 0).toLocaleString(locale)} {dict.profile.followers.toLocaleLowerCase(locale)}</span></>}
          </div>
        </div>
        {user.bio && <p className="max-w-xl text-[15px] leading-relaxed whitespace-pre-line">{user.bio}</p>}
        <div className="flex flex-wrap justify-center gap-x-5 gap-y-2 text-[13px] text-text-secondary sm:justify-start">
          {user.email && <span className="inline-flex min-w-0 flex-wrap items-center gap-2"><MailOutlined aria-hidden />{user.email}
            {!user.isEmailConfirmed && <Link href="/ca-nhan/bao-mat" className="font-semibold text-primary-ink! hover:underline">{locale === "en" ? "Confirm address" : "Xác nhận email"}</Link>}</span>}
          {!Number.isNaN(joined.getTime()) && <span className="inline-flex items-center gap-2"><CalendarOutlined aria-hidden />{dict.profile.joinedFrom} {joined.toLocaleDateString(locale, { month: "long", year: "numeric" })}</span>}
        </div>
        <div className="flex flex-wrap items-center justify-center gap-x-5 gap-y-1 pt-1 sm:justify-start">
          <Link href="/ca-nhan/edit" className={action}><EditOutlined aria-hidden />{dict.profile.editProfile}</Link>
          <Link href="/ca-nhan/bao-mat" className="inline-flex min-h-11 items-center gap-2 text-sm font-semibold text-primary-ink! hover:underline"><SafetyCertificateOutlined aria-hidden />{locale === "en" ? "Security and account" : "Bảo mật và tài khoản"}</Link>
          {admin && <Link href="/admin" className="inline-flex min-h-11 items-center gap-2 text-sm font-semibold text-primary-ink! hover:underline"><DashboardOutlined aria-hidden />{dict.profile.systemAdmin}</Link>}
        </div>
      </div>
    </div>
  );
}

function MemberProfile({ user }: { user: CurrentUserProfile }) {
  const { dict, locale } = useLanguage();
  const [period, setPeriod] = useState(30);
  const dashboard = useReaderDashboard(period);
  const following = useFollowingUserIds();
  const data = dashboard.data;
  const links = [
    { Icon: BookOutlined, label: dict.myPosts.tabSaved, short: dict.myPosts.shortSaved, href: "/bai-viet-cua-toi", count: data && (data.savedCount ?? 0) },
    { Icon: HistoryOutlined, label: dict.myPosts.tabHistory, short: dict.myPosts.shortHistory, href: "/bai-viet-cua-toi?tab=history" },
    { Icon: TeamOutlined, label: dict.myPosts.tabFollowing, short: dict.myPosts.shortFollowing, href: "/bai-viet-cua-toi?tab=following", count: following.data && (following.data.userIds?.length ?? 0) },
  ];

  return (
    <>
      <header className="overflow-hidden rounded-3xl border border-(--border-subtle) bg-(--surface-card) shadow-2xs">
        <Identity user={user} />
        <nav aria-label={dict.myPosts.library} className="grid grid-cols-3 divide-x divide-(--border-subtle) border-t border-(--border-subtle)">
          {links.map(({ Icon, label, short, href, count }) => (
            <Link key={href} href={href} aria-label={label} className="flex min-w-0 flex-col items-center justify-center gap-1 px-1 py-4 text-[13px] font-semibold text-inherit! transition-colors hover:bg-(--surface-muted)! sm:flex-row sm:gap-2 sm:text-sm lg:gap-3 lg:text-[15px]">
              <Icon aria-hidden className="text-lg text-primary-ink" />
              <span className="sm:hidden">{short}</span><span className="hidden sm:inline">{label}</span>
              {count != null && <span className="hidden rounded-full bg-(--primary-light) px-2.5 py-0.5 text-[13px] text-primary-ink tabular-nums sm:inline">{count.toLocaleString(locale)}</span>}
              <RightOutlined aria-hidden className="hidden! text-xs text-text-secondary lg:inline-flex!" />
            </Link>
          ))}
        </nav>
      </header>
      <section aria-labelledby="reading-title" className="space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <h2 id="reading-title" className="flex items-center gap-3 text-xl font-bold tracking-tight sm:text-2xl">
            <span aria-hidden className="h-5 w-1.5 rounded-full bg-primary-ink" />{dict.myPosts.readingSummary}
          </h2>
          <div role="group" aria-label={dict.reports.period} className="flex gap-1 rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-1 max-sm:w-full">
            {[7, 30, 90].map(days => (
              <button key={days} type="button" aria-pressed={days === period} onClick={() => setPeriod(days)}
                className="min-h-11 flex-1 cursor-pointer rounded-xl px-3 text-sm font-semibold whitespace-nowrap text-text-secondary transition-colors hover:bg-(--surface-muted) aria-pressed:bg-primary aria-pressed:text-white sm:px-5">
                {days} {dict.myPosts.days}
              </button>
            ))}
          </div>
        </div>
        <PublicRequestState error={dashboard.error} onRetry={() => void dashboard.mutate().catch(() => undefined)} />
        {dashboard.isLoading && <div role="status" className="h-80 rounded-2xl bg-(--surface-muted) motion-safe:animate-pulse"><span className="sr-only">{dict.common.loadingData}</span></div>}
        {data && <ReadingReport data={data} />}
      </section>
      <ProfileFeed data={data} loading={dashboard.isLoading} />
      <TelegramConnectionCard className="rounded-2xl! border-(--border-subtle)! bg-(--surface-card)! p-5! [&_button.ant-btn]:min-h-11 [&_p]:text-[13px]!" />
    </>
  );
}

export default function UserProfilePage() {
  const session = useAuthSession();
  return (
    <div className="flex min-h-screen flex-col bg-background text-foreground">
      <PublicHeader />
      <main className="mx-auto w-full min-w-0 max-w-7xl flex-1 space-y-6 px-4 py-5 sm:space-y-8 sm:px-6 sm:py-8">
        {session.isSessionLoading || session.error
          ? <PublicRequestState loading={session.isSessionLoading} error={session.error} onRetry={() => void session.mutate().catch(() => undefined)} />
          : session.isAuthenticated && session.user ? <MemberProfile key={session.user.id} user={session.user} /> : <GuestProfile />}
      </main>
      <PublicFooter />
    </div>
  );
}
