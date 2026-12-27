"use client";

import React, { useEffect, useState } from "react";
import Link from "next/link";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import {
  ArrowLeftOutlined,
  CompassOutlined,
  DashboardOutlined,
  HomeOutlined,
  InfoCircleOutlined,
  KeyOutlined,
  LockOutlined,
  LoginOutlined,
  MoonOutlined,
  ReloadOutlined,
  StopOutlined,
  SunOutlined,
} from "@ant-design/icons";
import { ConfigProvider, Tooltip, theme } from "antd";
import { useLanguage } from "@/contexts/LanguageContext";
import { useTheme } from "@/contexts/ThemeContext";
import { getLocalReturnUrl } from "@/services/authService";

export interface ErrorStatusPageProps {
  statusCode: 401 | 403 | 404;
  title?: string;
  description?: string;
  returnUrl?: string;
  isAdmin?: boolean;
}

function VietBlogLeafMark({ className = "w-4 h-4" }: { className?: string }) {
  return (
    <svg
      viewBox="0 0 36 36"
      fill="none"
      xmlns="http://www.w3.org/2000/svg"
      className={className}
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

export const ErrorStatusPage: React.FC<ErrorStatusPageProps> = ({
  statusCode,
  title,
  description,
  returnUrl: customReturnUrl,
  isAdmin = false,
}) => {
  const router = useRouter();
  const pathname = usePathname();
  const searchParams = useSearchParams();
  const { isDark, toggleTheme } = useTheme();
  const { locale, dict, toggleLocale } = useLanguage();
  const isVi = locale === "vi";

  const [timestamp, setTimestamp] = useState<string>("");

  const queryString = searchParams.toString();
  const currentUrl = queryString ? `${pathname}?${queryString}` : pathname;

  useEffect(() => {
    const frameId = requestAnimationFrame(() => {
      setTimestamp(
        new Date().toLocaleTimeString(isVi ? "vi-VN" : "en-US") +
          " · " +
          new Date().toLocaleDateString(isVi ? "vi-VN" : "en-US"),
      );
    });
    return () => cancelAnimationFrame(frameId);
  }, [isVi]);

  const fallbackPath = isAdmin ? "/admin" : "/";
  const targetReturnUrl =
    customReturnUrl || getLocalReturnUrl(searchParams.get("returnUrl"), fallbackPath);

  const statusConfig = {
    401: {
      badge: isVi ? "401 · Cần đăng nhập" : "401 · Sign in required",
      badgeClass:
        "bg-amber-50 dark:bg-amber-950/40 border-amber-200 dark:border-amber-800/70 text-amber-700 dark:text-amber-300",
      icon: <LockOutlined className="text-xl text-amber-600 dark:text-amber-400" />,
      iconBoxClass:
        "bg-amber-50 dark:bg-amber-950/40 border-amber-200 dark:border-amber-800/70",
      title: title || dict.adminAuth.error401Title,
      subtitle: description || dict.adminAuth.error401Desc,
      causes: isVi
        ? [
            "Phiên đăng nhập đã hết hạn sau một thời gian không thao tác.",
            "Bạn chưa đăng nhập hoặc đã đăng xuất trên thiết bị khác.",
          ]
        : [
            "Your session expired after a period of inactivity.",
            "You are not signed in yet or signed out on another device.",
          ],
      solution: isVi
        ? "Đăng nhập lại để quay về đúng trang bạn vừa mở."
        : "Sign in again to return directly to the page you were viewing.",
      primaryAction: {
        label: dict.adminAuth.loginButton,
        href: `${isAdmin ? "/admin/login" : "/login"}?returnUrl=${encodeURIComponent(targetReturnUrl)}`,
        icon: <LoginOutlined />,
      },
    },
    403: {
      badge: isVi ? "403 · Không có quyền" : "403 · Access denied",
      badgeClass:
        "bg-rose-50 dark:bg-rose-950/40 border-rose-200 dark:border-rose-800/70 text-rose-700 dark:text-rose-300",
      icon: <StopOutlined className="text-xl text-rose-600 dark:text-rose-400" />,
      iconBoxClass:
        "bg-rose-50 dark:bg-rose-950/40 border-rose-200 dark:border-rose-800/70",
      title: title || dict.adminAuth.error403Title,
      subtitle: description || dict.adminAuth.error403Desc,
      causes: isVi
        ? [
            "Tài khoản hiện tại chưa được cấp quyền cho tính năng này.",
            "Khu vực này chỉ dành cho vai trò được phân quyền phù hợp.",
          ]
        : [
            "Your current account has not been granted access to this feature.",
            "This area is reserved for authorized roles.",
          ],
      solution: isVi
        ? "Liên hệ quản trị viên nếu bạn cần được cấp thêm quyền truy cập."
        : "Contact an administrator if you need access to this page.",
      primaryAction: {
        label: isAdmin ? dict.adminAuth.backToDashboard : dict.adminAuth.goHome,
        href: isAdmin ? "/admin" : "/",
        icon: isAdmin ? <DashboardOutlined /> : <HomeOutlined />,
      },
    },
    404: {
      badge: isVi ? "404 · Không tìm thấy" : "404 · Not found",
      badgeClass:
        "bg-sky-50 dark:bg-sky-950/40 border-sky-200 dark:border-sky-800/70 text-sky-700 dark:text-sky-300",
      icon: <CompassOutlined className="text-xl text-sky-600 dark:text-sky-400" />,
      iconBoxClass:
        "bg-sky-50 dark:bg-sky-950/40 border-sky-200 dark:border-sky-800/70",
      title: title || dict.adminAuth.error404Title,
      subtitle: description || dict.adminAuth.error404Desc,
      causes: isVi
        ? [
            "Đường dẫn nhập chưa chính xác hoặc liên kết đã cũ.",
            "Nội dung này đã bị gỡ bỏ hoặc chuyển sang địa chỉ mới.",
          ]
        : [
            "The URL may contain a typo or be outdated.",
            "This content may have been removed or moved.",
          ],
      solution: isVi
        ? "Kiểm tra lại đường dẫn hoặc quay về trang chính để tiếp tục."
        : "Check the URL or return to the main workspace to continue.",
      primaryAction: {
        label: isAdmin ? dict.adminAuth.backToDashboard : dict.adminAuth.goHome,
        href: isAdmin ? "/admin" : "/",
        icon: isAdmin ? <DashboardOutlined /> : <HomeOutlined />,
      },
    },
  }[statusCode];

  return (
    <ConfigProvider
      theme={{
        algorithm: isDark ? theme.darkAlgorithm : theme.defaultAlgorithm,
        token: {
          colorPrimary: isDark ? "#2a6f63" : "#235c52",
          borderRadius: 8,
          fontFamily: "var(--font-sans)",
          ...(isDark
            ? {
                colorBgContainer: "#131922",
                colorBgElevated: "#18202b",
                colorText: "#f8fafc",
                colorTextSecondary: "#94a3b8",
                colorBorder: "#1e2836",
              }
            : {
                colorBgContainer: "#ffffff",
                colorBgElevated: "#ffffff",
                colorText: "#0f172a",
                colorTextSecondary: "#475569",
                colorBorder: "#e6e9e7",
              }),
        },
      }}
    >
      <div className="min-h-screen flex flex-col justify-between bg-[#fafaf9] dark:bg-[#0c1015] text-[var(--foreground)] px-4 py-4 sm:px-6 transition-colors duration-200">
        {/* Top Brand & Utility Bar */}
        <header className="w-full max-w-3xl mx-auto flex items-center justify-between gap-2 py-1">
          <Link
            href={isAdmin ? "/admin" : "/"}
            className="inline-flex items-center gap-2.5 min-h-[44px] sm:min-h-[36px] px-1 rounded-lg no-underline text-[var(--foreground)] hover:text-[#235c52] dark:hover:text-[#34d399] transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
          >
            <span className="w-8 h-8 rounded-lg bg-[#eef5f3] dark:bg-[rgba(42,111,99,0.18)] flex items-center justify-center flex-shrink-0">
              <VietBlogLeafMark className="w-4 h-4" />
            </span>
            <span className="flex flex-col leading-tight">
              <span className="font-semibold text-sm tracking-tight">VietBlog</span>
              <span className="text-[11px] text-[var(--text-secondary)]">
                {isAdmin
                  ? dict.admin.portalTitle
                  : isVi
                    ? "Tri thức & Câu chuyện"
                    : "Stories & Insights"}
              </span>
            </span>
          </Link>

          <div className="flex items-center gap-1.5">
            <Tooltip title={isVi ? dict.admin.languageEn : dict.admin.languageVi}>
              <button
                type="button"
                onClick={toggleLocale}
                aria-label={isVi ? dict.admin.languageEn : dict.admin.languageVi}
                className="min-w-[44px] min-h-[44px] sm:min-w-[36px] sm:min-h-[36px] sm:h-9 px-2.5 rounded-lg flex items-center justify-center text-[11px] font-semibold uppercase tracking-wider text-[var(--foreground)] hover:text-[#235c52] dark:hover:text-[#34d399] bg-[var(--surface-card)] hover:bg-[var(--surface-muted)] border border-[var(--border-subtle)] transition-colors cursor-pointer focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
              >
                {isVi ? "VI" : "EN"}
              </button>
            </Tooltip>

            <Tooltip title={isDark ? dict.admin.toggleThemeLight : dict.admin.toggleThemeDark}>
              <button
                type="button"
                onClick={toggleTheme}
                aria-label={isDark ? dict.admin.toggleThemeLight : dict.admin.toggleThemeDark}
                className="min-w-[44px] min-h-[44px] sm:min-w-[36px] sm:min-h-[36px] sm:w-9 sm:h-9 rounded-lg flex items-center justify-center text-[var(--text-secondary)] hover:text-[#235c52] dark:hover:text-[#34d399] bg-[var(--surface-card)] hover:bg-[var(--surface-muted)] border border-[var(--border-subtle)] transition-colors cursor-pointer focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
              >
                {isDark ? (
                  <SunOutlined className="text-sm text-amber-400" />
                ) : (
                  <MoonOutlined className="text-sm text-[#235c52]" />
                )}
              </button>
            </Tooltip>

            <Link
              href="/"
              className="inline-flex items-center gap-1.5 min-h-[44px] sm:min-h-[36px] sm:h-9 px-3 rounded-lg bg-[var(--surface-card)] hover:bg-[var(--surface-muted)] border border-[var(--border-subtle)] text-xs font-medium text-[var(--foreground)] hover:text-[#235c52] dark:hover:text-[#34d399] transition-colors no-underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
            >
              <HomeOutlined />
              <span className="hidden sm:inline">{dict.adminAuth.goHome}</span>
            </Link>
          </div>
        </header>

        {/* Main Card Content */}
        <main className="w-full max-w-lg mx-auto my-auto py-6">
          <div className="bg-[var(--surface-card)] border border-[var(--border-subtle)] rounded-xl p-6 sm:p-8 text-center transition-colors">
            <div className="inline-flex items-center justify-center mb-3">
              <div
                className={`w-11 h-11 rounded-lg border flex items-center justify-center ${statusConfig.iconBoxClass}`}
              >
                {statusConfig.icon}
              </div>
            </div>

            <div className="flex flex-col items-center mb-3">
              <span
                className={`px-2.5 py-0.5 rounded-md text-[11px] font-medium border mb-2 tabular-nums ${statusConfig.badgeClass}`}
              >
                {statusConfig.badge}
              </span>
              <div className="text-3xl sm:text-4xl font-bold tracking-tight text-[var(--foreground)] leading-none tabular-nums">
                {statusCode}
              </div>
            </div>

            <h1 className="text-xl font-semibold tracking-tight text-[var(--foreground)] mb-1.5">
              {statusConfig.title}
            </h1>
            <p className="text-[13px] text-[var(--text-secondary)] max-w-md mx-auto leading-relaxed mb-5">
              {statusConfig.subtitle}
            </p>

            {/* Concise Cause Breakdown */}
            <div className="text-left bg-[var(--surface-muted)] border border-[var(--border-subtle)] rounded-lg p-3.5 mb-5 text-xs">
              <div className="flex items-center gap-1.5 font-semibold text-[var(--foreground)] text-xs mb-2">
                <InfoCircleOutlined className="text-[#235c52] dark:text-[#34d399]" />
                <span>{isVi ? "Nguyên nhân & gợi ý" : "Causes & next steps"}</span>
              </div>
              <ul className="space-y-1 text-[var(--text-secondary)] text-xs leading-relaxed m-0 p-0 list-none">
                {statusConfig.causes.map((cause, idx) => (
                  <li key={idx} className="flex items-start gap-2">
                    <span
                      aria-hidden="true"
                      className="text-[#235c52] dark:text-[#34d399] font-semibold"
                    >
                      •
                    </span>
                    <span>{cause}</span>
                  </li>
                ))}
              </ul>
              <div className="pt-2 mt-2.5 border-t border-[var(--border-subtle)] text-[#235c52] dark:text-[#34d399] text-xs font-medium flex items-center gap-1.5">
                <KeyOutlined className="flex-shrink-0" />
                <span>{statusConfig.solution}</span>
              </div>
            </div>

            {/* Action Buttons */}
            <div className="flex flex-wrap items-center justify-center gap-2">
              <Link
                href={statusConfig.primaryAction.href}
                className="inline-flex items-center justify-center gap-1.5 min-h-[44px] sm:min-h-[36px] px-4 rounded-lg font-medium text-xs !text-white !bg-[#235c52] hover:!bg-[#1b4941] dark:!bg-[#2a6f63] dark:hover:!bg-[#358376] transition-colors no-underline hover:!text-white focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
              >
                {statusConfig.primaryAction.icon}
                <span>{statusConfig.primaryAction.label}</span>
              </Link>

              <button
                type="button"
                onClick={() => router.back()}
                className="inline-flex items-center justify-center gap-1.5 min-h-[44px] sm:min-h-[36px] px-3.5 rounded-lg font-medium text-xs text-[var(--foreground)] hover:text-[#235c52] dark:hover:text-[#34d399] bg-[var(--surface-card)] hover:bg-[var(--surface-muted)] border border-[var(--border-subtle)] transition-colors cursor-pointer focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
              >
                <ArrowLeftOutlined />
                <span>{dict.common.back}</span>
              </button>

              <button
                type="button"
                onClick={() => window.location.reload()}
                className="inline-flex items-center justify-center gap-1.5 min-h-[44px] sm:min-h-[36px] px-3.5 rounded-lg font-medium text-xs text-[var(--text-secondary)] hover:text-[var(--foreground)] bg-[var(--surface-muted)] hover:bg-[#e6e9e7] dark:hover:bg-[#1e2836] border border-[var(--border-subtle)] transition-colors cursor-pointer focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
              >
                <ReloadOutlined />
                <span>{dict.common.retry}</span>
              </button>
            </div>
          </div>
        </main>

        {/* Footer Metadata */}
        <footer className="w-full max-w-3xl mx-auto py-2 text-[11px] text-[var(--text-secondary)] flex flex-col sm:flex-row items-center justify-between gap-1.5 border-t border-[var(--border-subtle)]">
          <div className="flex items-center gap-2">
            <span className="w-1.5 h-1.5 rounded-full bg-[#235c52] dark:bg-[#34d399]" />
            <span className="font-medium text-[var(--foreground)]">
              VietBlog · {isVi ? "Truy cập an toàn" : "Safe Access"}
            </span>
          </div>

          <div className="text-[11px] text-[var(--text-secondary)] flex flex-wrap items-center justify-center gap-3 tabular-nums">
            {currentUrl && (
              <span className="truncate max-w-[220px] sm:max-w-xs">
                {isVi ? "Đường dẫn:" : "Path:"} {currentUrl}
              </span>
            )}
            {timestamp && <span>{timestamp}</span>}
          </div>
        </footer>
      </div>
    </ConfigProvider>
  );
};
