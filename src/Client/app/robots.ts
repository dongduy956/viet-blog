import type { MetadataRoute } from "next";
import { connection } from "next/server";
import { getSiteUrl } from "@/services/publicContent.server";

export default async function robots(): Promise<MetadataRoute.Robots> {
    await connection();
    return {
        rules: {
            userAgent: "*",
            allow: "/",
            disallow: [
                "/admin", "/api/", "/b/", "/login", "/register", "/forgot-password", "/reset-password",
                "/confirm-email", "/newsletter/", "/ca-nhan", "/bai-viet-cua-toi", "/tim-kiem",
            ],
        },
        sitemap: `${getSiteUrl()}/sitemap.xml`,
    };
}
