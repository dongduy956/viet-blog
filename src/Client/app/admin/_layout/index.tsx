"use client";

import { cdnThumbnail } from "@/libs/cdnImage";
import { usePrivateMutation } from "@/libs/api";
import { useCurrentUser, useUser } from "@/services/userService";
import {
  MenuFoldOutlined,
  MenuUnfoldOutlined,
  UserOutlined,
  GlobalOutlined,
  MenuOutlined,
  CloseOutlined,
  SunOutlined,
  MoonOutlined,
  SearchOutlined,
} from "@ant-design/icons";
import {
  App,
  Avatar,
  ConfigProvider,
  Drawer,
  Dropdown,
  Layout,
  Menu,
  Spin,
  theme,
  Tooltip,
} from "antd";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import React, { useCallback, useEffect, useMemo, useState } from "react";
import {
  isStandaloneAdminPath,
  performAdminLogout,
  useAdminSidebarCollapsed,
  useAuthGuard,
} from "./hooks";
import { ACTION_BITS, canAccessAdminPath, hasPermission } from "./permissions";
import {
  getMenuItems,
  getRailMenuItems,
  resolveSelectedMenuKey,
  resolveSelectedRailKey,
} from "./menuItems";
import { getUserMenuItems } from "./userMenuItems";
import { TopLoadingBar } from "@/components/common/TopLoadingBar";
import { ExportJobTracker } from "@/components/admin/ExportJobTracker";
import { ImportJobTracker } from "@/components/admin/ImportJobTracker";
import { SystemNotificationCenter } from "@/components/admin/SystemNotificationCenter";
import { AdminCommandPalette, buildAdminBreadcrumbs } from "@/components/admin/ui";
import { useTheme } from "@/contexts/ThemeContext";
import { useLanguage } from "@/contexts/LanguageContext";
import viVN from "antd/locale/vi_VN";
import enUS from "antd/locale/en_US";

const { Sider, Header, Content, Footer } = Layout;

function VietBlogLeafMark() {
  return (
    <svg
      viewBox="0 0 36 36"
      fill="none"
      xmlns="http://www.w3.org/2000/svg"
      className="w-5 h-5"
      aria-hidden="true"
    >
      <path
        d="M8.5 28C6.5 24 5.5 18 10 11C14.5 4 23 4.5 28 6.5C31.5 8 32.5 13 30 18C27 24 21 28 8.5 28Z"
        fill="#235c52"
      />
      <path
        d="M8.5 28C13 25 18 20 22 13"
        stroke="#ffffff"
        strokeWidth="2"
        strokeLinecap="round"
      />
      <path
        d="M17 26C19 23 23 20 27 19C29.5 18.5 30.5 16 30 14C29 10.5 24.5 11 22 13C18 16 15 21.5 17 26Z"
        fill="#34d399"
        opacity="0.9"
      />
    </svg>
  );
}

const AdminLayout = ({ children }: { children: React.ReactNode }) => {
  const { collapsed, setCollapsed } = useAdminSidebarCollapsed();
  const [mobileDrawerOpen, setMobileDrawerOpen] = useState(false);
  const [commandPaletteOpen, setCommandPaletteOpen] = useState(false);
  const router = useRouter();
  const pathname = usePathname();
  const { checking, access } = useAuthGuard();
  const { data: currentUser } = useCurrentUser(!checking && !!access);
  const { data: userDetails } = useUser(
    hasPermission(access, "users", ACTION_BITS.read) ? currentUser?.id : undefined,
  );
  const { isDark, toggleTheme } = useTheme();
  const { locale, dict, toggleLocale } = useLanguage();

  const menuItems = useMemo(() => getMenuItems(access, locale), [access, locale]);
  const railMenuItems = useMemo(() => getRailMenuItems(access, locale), [access, locale]);
  const selectedMenuKey = useMemo(() => resolveSelectedMenuKey(pathname, access), [pathname, access]);
  const selectedRailKey = useMemo(
    () => resolveSelectedRailKey(pathname, railMenuItems),
    [pathname, railMenuItems],
  );
  const breadcrumbs = useMemo(
    () => buildAdminBreadcrumbs(pathname, locale, hasPermission(access, "posts", ACTION_BITS.update)),
    [pathname, locale, access],
  );
  const localizedUserMenuItems = useMemo(
    () => getUserMenuItems(dict, access),
    [dict, access],
  );
  const isStandalonePage = isStandaloneAdminPath(pathname);

  const { trigger: triggerLogout } = usePrivateMutation("/api/auth/logout", "POST");

  // Auto-close mobile drawer if viewport is resized to desktop (>= 1024px)
  useEffect(() => {
    const handleResize = () => {
      if (window.innerWidth >= 1024) {
        setMobileDrawerOpen(false);
      }
    };
    window.addEventListener("resize", handleResize);
    return () => window.removeEventListener("resize", handleResize);
  }, []);

  // Global Cmd/Ctrl + K shortcut for Admin Command Palette
  useEffect(() => {
    if (isStandalonePage) return;

    const handleKeyDown = (event: KeyboardEvent) => {
      if ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === "k") {
        event.preventDefault();
        setCommandPaletteOpen((prev) => !prev);
      }
    };

    window.addEventListener("keydown", handleKeyDown);
    return () => window.removeEventListener("keydown", handleKeyDown);
  }, [isStandalonePage]);

  const onMenuClick = useCallback(
    (info: { key: string }) => {
      setMobileDrawerOpen(false);
      if (info.key === "logout") {
        void performAdminLogout(router, triggerLogout);
      } else if (info.key.startsWith("/")) {
        router.push(info.key);
      }
    },
    [router, triggerLogout],
  );

  const primaryColor = isDark ? "#2a6f63" : "#235c52";

  if (isStandalonePage) {
    return (
      <ConfigProvider
        locale={locale === "vi" ? viVN : enUS}
        theme={{
          algorithm: isDark ? theme.darkAlgorithm : theme.defaultAlgorithm,
          token: {
            colorPrimary: primaryColor,
            borderRadius: 8,
            fontFamily: "var(--font-sans)",
            ...(isDark
              ? {
                  colorBgLayout: "#0c1015",
                  colorTextPlaceholder: "#94a3b8",
                  colorBgContainer: "#131922",
                  colorBgElevated: "#18202b",
                  colorText: "#f8fafc",
                  colorTextSecondary: "#94a3b8",
                  colorBorder: "#1e2836",
                }
              : {
                  colorBgLayout: "#fafaf9",
                  colorTextPlaceholder: "#64748b",
                  colorBgContainer: "#ffffff",
                  colorBorder: "#e6e9e7",
                }),
          },
        }}
      >
        <App>
          <TopLoadingBar isLoading={checking} />
          {children}
        </App>
      </ConfigProvider>
    );
  }

  if (checking || !canAccessAdminPath(pathname, access)) {
    return (
      <div className="min-h-screen flex items-center justify-center bg-[#fafaf9] dark:bg-[#0c1015]">
        <Spin size="large" />
      </div>
    );
  }

  const toggleAriaLabel = collapsed ? dict.admin.expandMenu : dict.admin.collapseMenu;

  return (
    <ConfigProvider
      locale={locale === "vi" ? viVN : enUS}
      theme={{
        algorithm: isDark ? theme.darkAlgorithm : theme.defaultAlgorithm,
        token: {
          colorPrimary: primaryColor,
          borderRadius: 8,
          fontFamily: "var(--font-sans)",
          colorTextPlaceholder: isDark ? "#94a3b8" : "#64748b",
          ...(isDark
            ? {
                colorBgLayout: "#0c1015",
                colorBgContainer: "#131922",
                colorBgElevated: "#18202b",
                colorText: "#f8fafc",
                colorTextSecondary: "#94a3b8",
                colorBorder: "#1e2836",
                colorBorderSecondary: "#1e2836",
              }
            : {
                colorBgLayout: "#fafaf9",
                colorBgContainer: "#ffffff",
                colorBorder: "#e6e9e7",
                colorBorderSecondary: "#e6e9e7",
              }),
        },
        components: {
          Select: {
            optionHeight: 40,
            optionPadding: "9px 12px",
            optionActiveBg: isDark ? "#243040" : "#f4f6f5",
            optionSelectedBg: isDark ? "#17362f" : "#e5f2ee",
            optionSelectedColor: isDark ? "#6ee7b7" : "#194d43",
          },
          Menu: {
            itemBg: "transparent",
            subMenuItemBg: isDark ? "#18202b" : "#f4f6f5",
            itemSelectedBg: isDark
              ? "rgba(42, 111, 99, 0.18)"
              : "#eef5f3",
            itemColor: isDark ? "#94a3b8" : "#475569",
            itemSelectedColor: isDark ? "#34d399" : "#235c52",
            itemHoverColor: isDark ? "#34d399" : "#235c52",
            itemHoverBg: isDark ? "#18202b" : "#f4f6f5",
            groupTitleColor: isDark ? "#64748b" : "#64748b",
          },
          Table: isDark
            ? {
                headerBg: "#18202b",
                headerColor: "#94a3b8",
                rowHoverBg: "rgba(30, 40, 54, 0.55)",
                borderColor: "#1e2836",
              }
            : {
                headerBg: "#f4f6f5",
                headerColor: "#475569",
                rowHoverBg: "#fafaf9",
                borderColor: "#e6e9e7",
              },
        },
      }}
    >
      <App>
        <ExportJobTracker />
        <ImportJobTracker />
        <TopLoadingBar isLoading={checking} />
        <AdminCommandPalette
          open={commandPaletteOpen}
          onClose={() => setCommandPaletteOpen(false)}
          access={access}
          locale={locale}
          isDark={isDark}
          onToggleTheme={toggleTheme}
        />

        <Layout className="min-h-screen bg-[#fafaf9] dark:bg-[#0c1015] transition-colors duration-200">
          {/* Desktop Fixed Expandable Icon Rail (60px / 220px) */}
          <div className="hidden lg:block">
            <Sider
              trigger={null}
              collapsible
              collapsed={collapsed}
              collapsedWidth={60}
              width={220}
              className="!fixed !left-0 !top-0 !bottom-0 z-50 !bg-white dark:!bg-[#131922] border-r border-[#e6e9e7] dark:border-[#1e2836] transition-all duration-200"
            >
              <div className="flex flex-col h-full">
                {/* Brand Header (56px) */}
                <div className="h-14 flex items-center justify-between px-3 border-b border-[#e6e9e7] dark:border-[#1e2836] flex-shrink-0">
                  <Link
                    href="/admin"
                    className={`flex items-center gap-2.5 no-underline rounded-lg min-h-[36px] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399] ${
                      collapsed ? "mx-auto justify-center px-1" : "px-1 overflow-hidden"
                    }`}
                    title={dict.admin.portalTitle}
                    aria-label={dict.admin.portalTitle}
                  >
                    <div className="w-8 h-8 rounded-lg bg-[#eef5f3] dark:bg-[rgba(42,111,99,0.18)] text-[#235c52] dark:text-[#34d399] flex items-center justify-center flex-shrink-0">
                      <VietBlogLeafMark />
                    </div>
                    {!collapsed && (
                      <div className="flex flex-col truncate">
                        <span className="text-[var(--foreground)] text-[14px] font-semibold tracking-tight truncate leading-tight">
                          VietBlog
                        </span>
                        <span className="text-[11px] text-[#235c52] dark:text-[#34d399] font-medium truncate leading-tight">
                          {dict.admin.portalSubtitle}
                        </span>
                      </div>
                    )}
                  </Link>
                </div>

                {/* Menu Navigation */}
                <nav
                  aria-label={dict.admin.allRightsNav}
                  className="py-2 overflow-y-auto flex-1"
                >
                  <Menu
                    key={collapsed ? "rail" : "full"}
                    theme={isDark ? "dark" : "light"}
                    mode="inline"
                    selectedKeys={[collapsed ? selectedRailKey : selectedMenuKey]}
                    defaultOpenKeys={collapsed ? [] : ["reports", "settings"]}
                    items={collapsed ? railMenuItems : menuItems}
                    onClick={onMenuClick}
                    className="!bg-transparent border-r-0 font-medium text-[13px]"
                    styles={{
                      item: {
                        marginInline: collapsed ? 8 : 10,
                        marginBlock: 2,
                        borderRadius: 8,
                        width: collapsed ? "calc(100% - 16px)" : "calc(100% - 20px)",
                      },
                    }}
                  />
                </nav>

                {/* Bottom Expand / Collapse Toggle */}
                <div className="p-2 border-t border-[#e6e9e7] dark:border-[#1e2836] flex-shrink-0">
                  <Tooltip
                    title={collapsed ? dict.admin.expandMenu : undefined}
                    placement="right"
                  >
                    <button
                      type="button"
                      onClick={() => setCollapsed((prev) => !prev)}
                      aria-label={toggleAriaLabel}
                      className={`w-full min-h-[36px] px-2.5 rounded-lg flex items-center gap-2 text-xs font-medium text-[var(--text-secondary)] hover:text-[#235c52] dark:hover:text-[#34d399] hover:bg-[#f4f6f5] dark:hover:bg-[#18202b] transition-colors cursor-pointer focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399] ${
                        collapsed ? "justify-center" : "justify-start"
                      }`}
                    >
                      {collapsed ? (
                        <MenuUnfoldOutlined className="text-sm" />
                      ) : (
                        <>
                          <MenuFoldOutlined className="text-sm" />
                          <span className="truncate">{dict.admin.collapseMenu}</span>
                        </>
                      )}
                    </button>
                  </Tooltip>
                </div>
              </div>
            </Sider>
          </div>

          {/* Mobile & Tablet Navigation Drawer (< 1024px) */}
          <Drawer
            placement="left"
            open={mobileDrawerOpen}
            onClose={() => setMobileDrawerOpen(false)}
            size="min(280px, 85vw)"
            destroyOnHidden
            styles={{
              body: {
                padding: 0,
                backgroundColor: isDark ? "#131922" : "#ffffff",
                display: "flex",
                flexDirection: "column",
              },
              header: { display: "none" },
            }}
            className="lg:hidden"
          >
            <div className="h-14 flex items-center justify-between px-4 border-b border-[#e6e9e7] dark:border-[#1e2836] flex-shrink-0">
              <Link
                href="/admin"
                onClick={() => setMobileDrawerOpen(false)}
                className="flex items-center gap-2.5 no-underline rounded-lg min-h-[44px] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
              >
                <div className="w-8 h-8 rounded-lg bg-[#eef5f3] dark:bg-[rgba(42,111,99,0.18)] text-[#235c52] dark:text-[#34d399] flex items-center justify-center flex-shrink-0">
                  <VietBlogLeafMark />
                </div>
                <div className="flex flex-col">
                  <span className="text-[var(--foreground)] text-sm font-semibold tracking-tight leading-tight">
                    VietBlog
                  </span>
                  <span className="text-[11px] text-[#235c52] dark:text-[#34d399] font-medium leading-tight">
                    {dict.admin.portalSubtitle}
                  </span>
                </div>
              </Link>
              <button
                type="button"
                onClick={() => setMobileDrawerOpen(false)}
                className="min-w-[44px] min-h-[44px] flex items-center justify-center rounded-lg text-[var(--text-secondary)] hover:text-[var(--foreground)] hover:bg-[#f4f6f5] dark:hover:bg-[#18202b] transition-colors cursor-pointer focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                title={dict.nav.closeMenu}
                aria-label={dict.nav.closeMenu}
              >
                <CloseOutlined className="text-sm" />
              </button>
            </div>

            <nav
              aria-label={dict.admin.allRightsNav}
              className="py-2.5 overflow-y-auto flex-1"
            >
              <Menu
                theme={isDark ? "dark" : "light"}
                mode="inline"
                selectedKeys={[selectedMenuKey]}
                defaultOpenKeys={["reports", "settings"]}
                items={menuItems}
                onClick={onMenuClick}
                className="!bg-transparent border-r-0 font-medium text-[13px]"
              />
            </nav>

            <div className="p-3 border-t border-[#e6e9e7] dark:border-[#1e2836] flex-shrink-0">
              <Link
                href="/"
                target="_blank"
                onClick={() => setMobileDrawerOpen(false)}
                className="w-full min-h-[44px] px-3 rounded-lg border border-[#e6e9e7] dark:border-[#1e2836] bg-[#f4f6f5] dark:bg-[#18202b] text-[#235c52] dark:text-[#34d399] text-[13px] font-medium flex items-center justify-center gap-2 no-underline transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
              >
                <GlobalOutlined />
                <span>{dict.admin.viewWebsite}</span>
              </Link>
            </div>
          </Drawer>

          {/* Main Layout Area */}
          <Layout
            className={`transition-all duration-200 ${
              collapsed ? "lg:ml-[60px]" : "lg:ml-[220px]"
            } ml-0 min-w-0 bg-background! min-h-dvh! flex flex-col pt-14`}
          >
            {/* Sticky 56px Topbar */}
            <Header
              className={`!h-14 !px-3 sm:!px-6 flex items-center justify-between gap-2 sm:gap-4 !fixed !top-0 !right-0 ${
                collapsed ? "lg:!left-[60px]" : "lg:!left-[220px]"
              } !left-0 z-40 !bg-white/95 dark:!bg-[#131922]/95 backdrop-blur-md border-b border-[#e6e9e7] dark:border-[#1e2836] !leading-normal transition-all duration-200`}
            >
              {/* Topbar Left: Toggle + Breadcrumbs */}
              <div className="flex items-center gap-2 sm:gap-3 min-w-0 flex-1">
                <Tooltip title={toggleAriaLabel}>
                  <button
                    type="button"
                    onClick={() => {
                      if (typeof window !== "undefined" && window.innerWidth >= 1024) {
                        setCollapsed((prev) => !prev);
                      } else {
                        setMobileDrawerOpen(true);
                      }
                    }}
                    className="flex items-center justify-center min-w-[44px] min-h-[44px] lg:min-w-[36px] lg:min-h-[36px] lg:w-9 lg:h-9 rounded-lg text-[var(--text-secondary)] hover:text-[#235c52] dark:hover:text-[#34d399] hover:bg-[#f4f6f5] dark:hover:bg-[#18202b] border border-[#e6e9e7] dark:border-[#1e2836] bg-white dark:bg-[#131922] transition-colors cursor-pointer flex-shrink-0 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                    aria-label={collapsed ? dict.admin.openNavigation : dict.admin.collapseMenu}
                  >
                    <span className="hidden lg:inline-flex items-center justify-center text-sm">
                      {collapsed ? <MenuUnfoldOutlined /> : <MenuFoldOutlined />}
                    </span>
                    <span className="inline-flex lg:hidden items-center justify-center text-base">
                      <MenuOutlined />
                    </span>
                  </button>
                </Tooltip>

                <Link href="/admin" aria-label={dict.admin.portalTitle} className="hidden min-[365px]:inline-flex sm:hidden min-h-11 items-center text-primary-ink! font-bold text-sm tracking-tight">Admin</Link>

                {/* Desktop / Tablet full breadcrumbs */}
                <nav
                  aria-label="Breadcrumb"
                  className="hidden sm:flex items-center gap-1.5 min-w-0 text-[13px]"
                >
                  <ol className="flex items-center gap-1.5 m-0 p-0 list-none min-w-0">
                    {breadcrumbs.map((crumb, index) => {
                      const isLast = index === breadcrumbs.length - 1;
                      return (
                        <li
                          key={`${crumb.label}-${index}`}
                          className="flex items-center gap-1.5 min-w-0"
                        >
                          {index > 0 && (
                            <span
                              aria-hidden="true"
                              className="text-[var(--text-secondary)] select-none"
                            >
                              /
                            </span>
                          )}
                          {crumb.href && !isLast ? (
                            <Link
                              href={crumb.href}
                              className="inline-flex items-center min-h-[36px] px-1 rounded-md text-[var(--text-secondary)] hover:text-[#235c52] dark:hover:text-[#34d399] transition-colors no-underline truncate focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                            >
                              {crumb.label}
                            </Link>
                          ) : (
                            <span
                              aria-current={isLast ? "page" : undefined}
                              className={`truncate ${
                                isLast
                                  ? "font-semibold text-[var(--foreground)]"
                                  : "text-[var(--text-secondary)]"
                              }`}
                            >
                              {crumb.label}
                            </span>
                          )}
                        </li>
                      );
                    })}
                  </ol>
                </nav>
              </div>

              {/* Topbar Right: Quick Jump, Live Site, VI/EN, Theme, Notifications, Profile */}
              <div className="flex items-center gap-1 min-[400px]:gap-1.5 sm:gap-2 leading-normal flex-shrink-0">
                {/* Cmd+K Quick Jump Trigger */}
                <Tooltip title={`${dict.admin.quickJump} (Ctrl/⌘ + K)`}>
                  <button
                    type="button"
                    onClick={() => setCommandPaletteOpen(true)}
                    aria-label={dict.admin.quickJump}
                    className="min-w-[44px] min-h-[44px] sm:min-w-0 sm:min-h-[36px] sm:h-9 px-2.5 rounded-lg flex items-center justify-center gap-2 text-xs text-[var(--text-secondary)] hover:text-[var(--foreground)] bg-[#f4f6f5] dark:bg-[#18202b] hover:border-[#235c52]/40 dark:hover:border-[#34d399]/40 border border-[#e6e9e7] dark:border-[#1e2836] transition-colors cursor-pointer flex-shrink-0 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                  >
                    <SearchOutlined className="text-sm" />
                    <span className="hidden md:inline font-medium">
                      {dict.admin.quickJump}
                    </span>
                    <kbd className="hidden sm:inline-flex items-center px-1.5 py-0.5 rounded border border-[#e6e9e7] dark:border-[#1e2836] bg-white dark:bg-[#131922] font-mono text-[10px] text-[var(--text-secondary)]">
                      ⌘K
                    </kbd>
                  </button>
                </Tooltip>

                {/* View Live Blog Link */}
                <Tooltip title={dict.admin.viewWebsite}>
                  <Link
                    href="/"
                    target="_blank"
                    aria-label={dict.admin.viewWebsite}
                    className="hidden sm:inline-flex items-center gap-1.5 min-h-[36px] h-9 px-2.5 rounded-lg bg-[#eef5f3] hover:bg-[#e2edea] dark:bg-[rgba(42,111,99,0.18)] dark:hover:bg-[rgba(42,111,99,0.28)] text-[#235c52] dark:text-[#34d399] border border-[#235c52]/25 dark:border-[#34d399]/25 font-medium text-xs transition-colors no-underline flex-shrink-0 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                  >
                    <GlobalOutlined className="text-sm flex-shrink-0" />
                    <span className="hidden xl:inline">{dict.admin.viewWebsite}</span>
                  </Link>
                </Tooltip>

                {/* Clean Text Language Toggle (VI / EN, zero emojis) */}
                <Tooltip title={dict.common.switchLang}>
                  <button
                    type="button"
                    onClick={toggleLocale}
                    aria-label={dict.common.switchLang}
                    className="min-w-[44px] min-h-[44px] sm:min-w-[36px] sm:min-h-[36px] sm:h-9 px-2 rounded-lg flex items-center justify-center text-[11px] font-semibold uppercase tracking-wider text-[var(--foreground)] hover:text-[#235c52] dark:hover:text-[#34d399] bg-white dark:bg-[#131922] hover:bg-[#f4f6f5] dark:hover:bg-[#18202b] border border-[#e6e9e7] dark:border-[#1e2836] transition-colors cursor-pointer flex-shrink-0 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                  >
                    {locale === "vi" ? "VI" : "EN"}
                  </button>
                </Tooltip>

                {/* Theme Toggle Button */}
                <Tooltip title={isDark ? dict.admin.toggleThemeLight : dict.admin.toggleThemeDark}>
                  <button
                    type="button"
                    onClick={toggleTheme}
                    className="flex items-center justify-center min-w-[44px] min-h-[44px] sm:min-w-[36px] sm:min-h-[36px] sm:w-9 sm:h-9 rounded-lg text-[var(--text-secondary)] hover:text-[#235c52] dark:hover:text-[#34d399] hover:bg-[#f4f6f5] dark:hover:bg-[#18202b] transition-colors border border-[#e6e9e7] dark:border-[#1e2836] bg-white dark:bg-[#131922] cursor-pointer flex-shrink-0 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                    aria-label={isDark ? dict.admin.toggleThemeLight : dict.admin.toggleThemeDark}
                  >
                    {isDark ? (
                      <SunOutlined className="text-sm text-amber-400" />
                    ) : (
                      <MoonOutlined className="text-sm text-[#235c52]" />
                    )}
                  </button>
                </Tooltip>

                <SystemNotificationCenter locale={locale} title={dict.admin.notifications} />

                {/* User Profile Dropdown */}
                <Dropdown
                  menu={{ items: localizedUserMenuItems, onClick: onMenuClick }}
                  placement="bottomRight"
                  trigger={["click"]}
                >
                  <button
                    type="button"
                    aria-label={dict.admin.profile}
                    title={dict.admin.profile}
                    className="flex items-center justify-center gap-2 cursor-pointer min-w-[44px] min-h-[44px] sm:min-w-0 sm:min-h-[36px] px-1.5 sm:px-2.5 rounded-lg bg-white dark:bg-[#131922] hover:bg-[#f4f6f5] dark:hover:bg-[#18202b] border border-[#e6e9e7] dark:border-[#1e2836] transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                  >
                    <Avatar
                      src={cdnThumbnail(currentUser?.avatarUrl)}
                      icon={<UserOutlined />}
                      size={26}
                      style={{
                        backgroundColor: "#235c52",
                        color: "#ffffff",
                      }}
                      className="flex-shrink-0"
                    />
                    <div className="hidden md:flex flex-col text-left justify-center leading-none">
                      <span className="text-xs font-semibold text-[var(--foreground)] leading-snug">
                        {currentUser?.displayName || currentUser?.username || access?.username}
                      </span>
                      <span className="text-[10px] text-[#235c52] dark:text-[#34d399] font-medium leading-none mt-0.5">
                        {userDetails?.roles?.map((role) => role.name).join(", ") ||
                          access?.roles.join(", ") ||
                          (locale === "vi" ? "Quyền tùy chỉnh" : "Custom permissions")}
                      </span>
                    </div>
                  </button>
                </Dropdown>
              </div>
            </Header>

            {/* Direct-on-Canvas Content (No outer rounded-2xl card wrapper) */}
            <Content className="admin-workspace flex-1! min-w-0 w-full px-4 py-5 sm:px-6 lg:px-8 max-w-[1440px] mx-auto">
              {children}
            </Content>

            {/* Footer */}
            <Footer className="px-3! text-center text-xs text-[var(--text-secondary)] !py-3 bg-transparent border-t border-[#e6e9e7] dark:border-[#1e2836] transition-colors">
              VietBlog © {new Date().getFullYear()} • {dict.common.allRightsReserved}
            </Footer>
          </Layout>
        </Layout>
      </App>
    </ConfigProvider>
  );
};

export default AdminLayout;
