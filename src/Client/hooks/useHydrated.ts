"use client";

import { useSyncExternalStore } from "react";

const subscribeToNothing = () => () => {};

/**
 * False during server rendering and hydration, true afterwards. Gate browser-only reads
 * such as localStorage on it so the first client render still matches the server HTML.
 */
export function useHydrated() {
    return useSyncExternalStore(subscribeToNothing, () => true, () => false);
}
