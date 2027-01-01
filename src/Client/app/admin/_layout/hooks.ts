import { useHydrated } from "@/hooks/useHydrated";
import { tokenStorage, usePrivateMutation } from "@/libs/api";
import { usePathname, useRouter } from "next/navigation";
import { useCallback, useEffect, useMemo, useState } from "react";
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

function readStoredCollapsed(): boolean {
  try {
    return window.localStorage.getItem(ADMIN_SIDEBAR_COLLAPSED_STORAGE_KEY) !== "false";
  } catch {
    // Ignore storage access errors in restricted browsing modes.
    return true;
  }
}

export const useAdminSidebarCollapsed = () => {
  const hydrated = useHydrated();
  const storedCollapsed = useMemo(() => (hydrated ? readStoredCollapsed() : true), [hydrated]);
  const [selectedCollapsed, setSelectedCollapsed] = useState<boolean | null>(null);

  const updateCollapsed = useCallback((next: boolean | ((prev: boolean) => boolean)) => {
    setSelectedCollapsed((prev) => {
      const resolved = typeof next === "function" ? next(prev ?? storedCollapsed) : next;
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
  }, [storedCollapsed]);

  return { collapsed: selectedCollapsed ?? storedCollapsed, setCollapsed: updateCollapsed };
};

export interface AdminGuardDecision {
  access: AdminAccess | null;
  /** Anything other than "allow" keeps the page hidden until the redirect lands. */
  outcome: "pending" | "allow" | "login" | "leaveLogin" | "forbidden";
  hasInvalidToken: boolean;
}

const PENDING_DECISION: AdminGuardDecision = {
  access: null,
  outcome: "pending",
  hasInvalidToken: false,
};

export function resolveAdminGuard(pathname: string, token: string | null): AdminGuardDecision {
  const isPublicPage = isStandaloneAdminPath(pathname);
  const access = token ? parseAdminAccessToken(token) : null;

  if (!access) {
    return { access, outcome: isPublicPage ? "allow" : "login", hasInvalidToken: Boolean(token) };
  }
  if (pathname === "/admin/login") {
    return { access, outcome: "leaveLogin", hasInvalidToken: false };
  }
  const allowed = isPublicPage || canAccessAdminPath(pathname, access);
  return { access, outcome: allowed ? "allow" : "forbidden", hasInvalidToken: false };
}

export const useAuthGuard = () => {
  const router = useRouter();
  const pathname = usePathname();
  const hydrated = useHydrated();
  // The token is read once per navigation, so logging in or out does not trigger a second redirect here.
  const decision = useMemo(
    () => (hydrated ? resolveAdminGuard(pathname, tokenStorage.getAccessToken()) : PENDING_DECISION),
    [hydrated, pathname],
  );

  useEffect(() => {
    if (decision.hasInvalidToken) {
      tokenStorage.clearTokens();
    }

    if (decision.outcome === "login") {
      router.replace(`/admin/login?returnUrl=${encodeURIComponent(pathname)}`);
    } else if (decision.outcome === "leaveLogin") {
      const returnUrl = new URL(window.location.href).searchParams.get(
        "returnUrl",
      );
      const safeReturnUrl =
        returnUrl?.startsWith("/") && !returnUrl.startsWith("//") && !returnUrl.includes("\\")
          ? returnUrl
          : "/admin";
      router.replace(safeReturnUrl);
    } else if (decision.outcome === "forbidden") {
      router.replace("/admin/403");
    }
  }, [decision, pathname, router]);

  return { checking: decision.outcome !== "allow", access: decision.access };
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
