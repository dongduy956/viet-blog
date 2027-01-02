"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { MediaImage } from "@/components/common/MediaImage";
import { usePathname } from "next/navigation";
import {
  ArrowRightOutlined, BookOutlined, CheckOutlined, CompassOutlined,
  DashboardOutlined, DownOutlined, FolderOutlined, GlobalOutlined, HomeOutlined,
  LogoutOutlined, MailOutlined, MenuOutlined, MoonOutlined, OrderedListOutlined, SafetyCertificateOutlined,
  SearchOutlined, SunOutlined, TeamOutlined, UserOutlined,
} from "@ant-design/icons";
import { Drawer, Dropdown, type MenuProps } from "antd";
import { AppLogo } from "./AppLogo";
import { HeaderSearch } from "./HeaderSearch";
import { NotificationBell } from "./NotificationBell";
import { useAuthSession } from "@/hooks/useAuthSession";
import { useTheme } from "@/contexts/ThemeContext";
import { useLanguage } from "@/contexts/LanguageContext";
import { useSiteSettings } from "@/services/settingsService";

const iconButton = "inline-flex size-11 shrink-0 cursor-pointer items-center justify-center rounded-full text-lg text-text-secondary! transition-colors hover:bg-(--primary-light) hover:text-primary-ink!";
const registerLink = "inline-flex min-h-11 items-center justify-center gap-2 rounded-full bg-primary! px-5 text-sm font-semibold whitespace-nowrap text-white! transition-colors hover:bg-(--primary-hover)! active:bg-(--primary-active)!";

export function PublicHeader() {
  const pathname = usePathname();
  const { user, isAuthenticated, isSessionLoading, logout } = useAuthSession();
  const { isDark, toggleTheme } = useTheme();
  const { locale, dict, toggleLocale } = useLanguage();
  const { registrationEnabled } = useSiteSettings();
  const [panel, setPanel] = useState<"menu" | "search" | null>(null);
  const close = () => setPanel(null);
  const openSearch = () => setPanel("search");
  const themeLabel = isDark ? dict.nav.toggleThemeLight : dict.nav.toggleThemeDark;
  const themeIcon = isDark ? <SunOutlined aria-hidden /> : <MoonOutlined aria-hidden />;

  useEffect(() => {
    function handleShortcut(event: KeyboardEvent) {
      if ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === "k" && !event.repeat) {
        event.preventDefault();
        setPanel(current => current === "search" ? null : "search");
      }
    }
    window.addEventListener("keydown", handleShortcut);
    return () => window.removeEventListener("keydown", handleShortcut);
  }, []);

  const navigation = [
    { label: dict.nav.home, href: "/", icon: <HomeOutlined /> },
    { label: dict.nav.articles, href: "/posts", icon: <CompassOutlined /> },
    { label: dict.nav.categories, href: "/categories", icon: <FolderOutlined /> },
    { label: dict.nav.series, href: "/series", icon: <OrderedListOutlined /> },
    { label: dict.nav.authors, href: "/authors", icon: <TeamOutlined /> },
    { label: dict.nav.contact, href: "/lien-he", icon: <MailOutlined /> },
  ].map(item => ({ ...item, active: pathname === item.href || pathname.startsWith(item.href + "/") }));

  const name = user?.displayName || user?.username || dict.common.member;
  const avatar = (
    <MediaImage src={user?.avatarUrl || "/images/avatar-placeholder.svg"} width={36} height={36}
      className="size-9 shrink-0 rounded-full object-cover" alt="" />
  );
  const profile = (
    <div className="flex min-w-0 items-center gap-3 py-2">
      {avatar}
      <div className="min-w-0">
        <div className="truncate text-sm font-bold text-foreground">{name}</div>
        <div className="max-w-48 truncate text-xs text-text-secondary">{user?.email || user?.username}</div>
      </div>
    </div>
  );
  const accountLinks = [
    { href: "/ca-nhan", label: dict.nav.profile, icon: <UserOutlined /> },
    { href: "/bai-viet-cua-toi", label: dict.nav.mySavedPosts, icon: <BookOutlined /> },
    { href: "/ca-nhan/bao-mat", label: locale === "en" ? "Security and account" : "Bảo mật và tài khoản", icon: <SafetyCertificateOutlined /> },
    ...(user?.roles?.some(role => /admin/i.test(role.name))
      ? [{ href: "/admin", label: dict.nav.admin, icon: <DashboardOutlined /> }] : []),
  ];
  const accountMenu: MenuProps["items"] = [
    { key: "summary", disabled: true, label: profile },
    { type: "divider" },
    ...accountLinks.map(item => ({
      key: item.href, label: <Link href={item.href} className="flex min-h-9 items-center gap-3">{item.icon}{item.label}</Link>,
    })),
    { type: "divider" },
    { key: "logout", danger: true, icon: <LogoutOutlined />, label: dict.nav.logout, onClick: () => void logout() },
  ];

  return (
    <>
      <header className="sticky top-0 z-50 border-b border-(--border-subtle) bg-(--surface-card)/95 backdrop-blur-lg">
        <div className="mx-auto flex h-16 max-w-7xl items-center gap-2 px-4 sm:h-[76px] sm:gap-5 sm:px-6 lg:gap-8">
          <AppLogo size="large" showSubtitle={false} className="min-w-0 shrink! gap-1!" />
          <nav aria-label={dict.nav.menu} className="hidden h-full shrink-0 items-stretch gap-5 lg:flex xl:gap-6">
            {navigation.map(({ href, label, active }) => (
              <Link key={href} href={href} aria-current={active ? "page" : undefined}
                // The footer has this link too. Without it the name of the site keeps its room on small laptops.
                className={`relative ${href === "/lien-he" ? "hidden xl:flex" : "flex"} items-center text-[15px] font-semibold whitespace-nowrap transition-colors hover:text-primary-ink! ${active ? "text-primary-ink! after:absolute after:inset-x-0 after:bottom-0 after:h-[3px] after:rounded-t-full after:bg-primary-ink" : "text-text-secondary!"}`}>
                {label}
              </Link>
            ))}
          </nav>

          <div className="ml-auto flex shrink-0 items-center gap-0.5 sm:gap-1">
            <button type="button" onClick={openSearch} aria-label={dict.common.search} aria-haspopup="dialog" aria-keyshortcuts="Control+K Meta+K"
              className={`${iconButton} xl:mr-2 xl:w-[190px] xl:gap-2.5 xl:border xl:border-(--border-subtle) xl:bg-(--surface-muted) xl:px-4 xl:hover:border-primary/40`}>
              <SearchOutlined aria-hidden />
              <span className="hidden flex-1 truncate text-left text-sm xl:block">{dict.search.title}</span>
            </button>
            <button type="button" onClick={toggleTheme} aria-label={themeLabel} title={themeLabel} className={`${iconButton} hidden! sm:inline-flex!`}>{themeIcon}</button>
            <button type="button" onClick={toggleLocale} aria-label={dict.common.switchLang} title={dict.common.switchLang}
              className="hidden h-11 cursor-pointer items-center gap-1.5 rounded-full px-2.5 text-sm font-semibold text-text-secondary uppercase hover:bg-(--primary-light) hover:text-primary-ink sm:flex">
              <GlobalOutlined aria-hidden className="text-base" />{locale}
            </button>
            <span aria-hidden className="mx-2 hidden h-6 w-px bg-(--border-subtle) sm:block" />
            {isSessionLoading ? (
              <span className="size-9 rounded-full bg-(--surface-muted)" />
            ) : isAuthenticated ? (
              <>
                {user && <NotificationBell key={user.id} userId={user.id} className={iconButton} />}
                <Dropdown menu={{ items: accountMenu }} trigger={["click"]} placement="bottomRight">
                  <button type="button" aria-label={`${dict.nav.profile} · ${name}`} aria-haspopup="menu"
                    className="flex h-11 min-w-11 cursor-pointer items-center justify-center gap-2 rounded-full p-1 text-foreground hover:bg-(--surface-muted) sm:pr-3">
                    {avatar}<DownOutlined aria-hidden className="hidden! text-xs sm:inline-flex!" />
                  </button>
                </Dropdown>
              </>
            ) : (
              <>
                {registrationEnabled && (
                  <Link href="/login" className="hidden min-h-11 items-center px-3 text-sm font-semibold whitespace-nowrap text-foreground! hover:text-primary-ink! sm:inline-flex">{dict.nav.login}</Link>
                )}
                <Link href={registrationEnabled ? "/login?tab=register" : "/login"} className={`${registerLink} max-sm:px-4`}>
                  {registrationEnabled ? dict.nav.register : dict.nav.login}<ArrowRightOutlined aria-hidden className="hidden! text-xs sm:inline-flex!" />
                </Link>
              </>
            )}
            <button type="button" onClick={() => setPanel("menu")} className={`${iconButton} lg:hidden!`}
              aria-label={dict.nav.menu} aria-expanded={panel === "menu"} aria-haspopup="dialog"><MenuOutlined aria-hidden /></button>
          </div>
        </div>
      </header>

      <HeaderSearch open={panel === "search"} onClose={close} />
      <Drawer open={panel === "menu"} onClose={close} placement="right" size="min(360px, 92vw)"
        title={<AppLogo size="medium" showSubtitle={false} />} closable={{ placement: "end" }}
        styles={{ body: { padding: 20 } }}>
        <div className="flex min-h-full flex-col gap-5">
          <button type="button" onClick={openSearch} className="flex min-h-12 cursor-pointer items-center gap-3 rounded-xl border border-(--border-subtle) bg-(--surface-muted) px-4 text-left text-text-secondary">
            <SearchOutlined aria-hidden />{dict.nav.searchPlaceholder}
          </button>
          <nav aria-label={dict.nav.menu} className="space-y-1">
            {navigation.map(({ href, label, icon, active }) => (
              <Link key={href} href={href} onClick={close} aria-current={active ? "page" : undefined}
                className={`flex min-h-12 items-center gap-3 rounded-xl px-4 text-[15px] font-semibold hover:bg-(--surface-muted)! ${active ? "bg-(--primary-light)! text-primary-ink!" : "text-foreground!"}`}>
                {icon}{label}{active && <CheckOutlined aria-hidden className="ml-auto" />}
              </Link>
            ))}
          </nav>
          <div className="mt-auto space-y-4 border-t border-(--border-subtle) pt-4">
            <div className="flex gap-2">
              <button type="button" onClick={toggleTheme} aria-label={themeLabel}
                className="flex min-h-11 flex-1 cursor-pointer items-center justify-center gap-2 rounded-xl bg-(--surface-muted) font-medium">
                {themeIcon}{isDark ? dict.nav.light : dict.nav.dark}
              </button>
              <button type="button" onClick={toggleLocale} aria-label={dict.common.switchLang}
                className="flex min-h-11 flex-1 cursor-pointer items-center justify-center gap-2 rounded-xl bg-(--surface-muted) font-medium uppercase">
                <GlobalOutlined aria-hidden />{locale}
              </button>
            </div>
            {isAuthenticated ? (
              <div>
                {profile}
                {accountLinks.map(({ href, icon, label }) => (
                  <Link key={href} href={href} onClick={close} className="flex min-h-11 items-center gap-3 font-medium text-foreground!">{icon}{label}</Link>
                ))}
                <button type="button" onClick={() => { close(); void logout(); }} className="flex min-h-11 cursor-pointer items-center gap-3 font-medium text-red-600 dark:text-red-400">
                  <LogoutOutlined />{dict.nav.logout}
                </button>
              </div>
            ) : (
              <div className="grid gap-2">
                <Link onClick={close} href="/login" className="flex min-h-11 items-center justify-center rounded-full border border-(--border-subtle) font-semibold text-foreground!">{dict.nav.login}</Link>
                {registrationEnabled && <Link onClick={close} href="/login?tab=register" className={registerLink}>{dict.nav.register}<ArrowRightOutlined aria-hidden /></Link>}
              </div>
            )}
          </div>
        </div>
      </Drawer>
    </>
  );
}
