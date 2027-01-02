"use server";

import { updateTag } from "next/cache";
import { PUBLIC_SETTINGS_TAG } from "./siteSettings.server";

/** Drops the server copy of the public settings, so new titles and icons show without waiting for it to expire. */
export async function refreshPublicSettings() {
    updateTag(PUBLIC_SETTINGS_TAG);
}
