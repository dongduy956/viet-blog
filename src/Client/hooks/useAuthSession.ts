"use client";

import { useSyncExternalStore } from "react";
import { AUTH_CHANGED_EVENT, tokenStorage } from "@/libs/api";
import { useCurrentUser } from "@/services/userService";
import { logout } from "@/services/authService";

export function subscribeToSession(onChange: () => void) {
    window.addEventListener(AUTH_CHANGED_EVENT, onChange);
    window.addEventListener("storage", onChange);
    return () => {
        window.removeEventListener(AUTH_CHANGED_EVENT, onChange);
        window.removeEventListener("storage", onChange);
    };
}

export function useAuthSession() {
    // Storage is unknown during hydration. Avoid loading guest content until it is read.
    const tokenPresent = useSyncExternalStore(
        subscribeToSession,
        () => Boolean(tokenStorage.getAccessToken()),
        () => null,
    );
    const hasToken = tokenPresent === true;
    const userQuery = useCurrentUser(hasToken);

    return {
        ...userQuery,
        user: userQuery.data ?? null,
        hasToken,
        isAuthenticated: hasToken && Boolean(userQuery.data),
        isSessionLoading: tokenPresent === null || (hasToken && userQuery.isLoading),
        logout,
    };
}
