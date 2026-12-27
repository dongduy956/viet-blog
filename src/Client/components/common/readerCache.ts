import { mutate } from "swr";

export function refreshReaderData() {
    return mutate(key => {
        const url = typeof key === "string" ? key : Array.isArray(key) ? key[0] : undefined;
        return typeof url === "string" && (
            /^\/api\/posts\/(saved|history|reader-dashboard)(?:[/?]|$)/.test(url) ||
            /^\/api\/authors\/following(?:[/?]|$)/.test(url)
        );
    }, undefined, { revalidate: true });
}
