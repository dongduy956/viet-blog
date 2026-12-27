import { tokenStorage, usePrivateMutation } from "@/libs/api";
import { usePathname, useRouter } from "next/navigation";
import { useCallback, useEffect, useState } from "react";
import { canAccessAdminPath, parseAdminAccessToken, type AdminAccess } from "./permissions";

export const ADMIN_SIDEBAR_COLLAPSED_STORAGE_KEY = "vietblog_admin_sidebar_collapsed";

const STANDALONE_ADMIN_PATHS = new Set([
  "/admin/login",
  "/admin/register",
  "/admin/forgot-password",
  "/admin/401",
  "/admin/403",
  "/admin/404",
]);

export function isStandaloneAdminPath(pathname: string): boolean {
  return STANDALONE_ADMIN_PATHS.has(pathname);
}

export const useAdminSidebarCollapsed = () => {
  const [collapsed, setCollapsed] = useState(true);

  useEffect(() => {
    try {
      const stored = window.localStorage.getItem(ADMIN_SIDEBAR_COLLAPSED_STORAGE_KEY);
      if (stored === "false") {
        setCollapsed(false);
      } else if (stored === "true") {
        setCollapsed(true);
      }
    } catch {
      // Ignore storage access errors in restricted browsing modes.
    }
  }, []);

  const updateCollapsed = useCallback((next: boolean | ((prev: boolean) => boolean)) => {
    setCollapsed((prev) => {
      const resolved = typeof next === "function" ? next(prev) : next;
      try {
        window.localStorage.setItem(
          ADMIN_SIDEBAR_COLLAPSED_STORAGE_KEY,
          String(resolved),
        );
      } catch {
        // Ignore storage write errors.
      }
      return resolved;
    });
  }, []);

  return { collapsed, setCollapsed: updateCollapsed };
};

export const useAuthGuard = () => {
  const router = useRouter();
  const pathname = usePathname();
  const [checking, setChecking] = useState(true);
  const [access, setAccess] = useState<AdminAccess | null>(null);

  useEffect(() => {
    setChecking(true);
    const token = tokenStorage.getAccessToken();
    const isPublicPage = isStandaloneAdminPath(pathname);

    if (!token) {
      setAccess(null);
      if (!isPublicPage) {
        const returnUrl = encodeURIComponent(pathname);
        router.replace(`/admin/login?returnUrl=${returnUrl}`);
        return;
      }

      setChecking(false);
      return;
    }

    const parsedAccess = parseAdminAccessToken(token);
    if (!parsedAccess) {
      tokenStorage.clearTokens();
      setAccess(null);
      if (!isPublicPage) {
        const returnUrl = encodeURIComponent(pathname);
        router.replace(`/admin/login?returnUrl=${returnUrl}`);
        return;
      }

      setChecking(false);
      return;
    }

    setAccess(parsedAccess);

    if (pathname === "/admin/login") {
      const returnUrl = new URL(window.location.href).searchParams.get(
        "returnUrl",
      );
      const safeReturnUrl =
        returnUrl?.startsWith("/") && !returnUrl.startsWith("//") && !returnUrl.includes("\\")
          ? returnUrl
          : "/admin";
      router.replace(safeReturnUrl);
      return;
    }

    if (!isPublicPage && !canAccessAdminPath(pathname, parsedAccess)) {
      router.replace("/admin/403");
      return;
    }

    setChecking(false);
  }, [router, pathname]);

  return { checking, access };
};

export const performAdminLogout = async (
  router: ReturnType<typeof useRouter>,
  triggerLogout: ReturnType<typeof usePrivateMutation>["trigger"],
) => {
  try {
    const refreshToken = tokenStorage.getRefreshToken();
    if (refreshToken) {
      await triggerLogout({ refreshToken });
    }
  } catch {
    // Still clear local session even if remote revocation fails.
  } finally {
    tokenStorage.clearTokens();
    router.replace("/admin/login");
  }
};
