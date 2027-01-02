import type { Metadata } from "next";
import { connection } from "next/server";
import { pageMetadata } from "@/libs/seo";
import { loadPublicSiteSettings } from "@/services/siteSettings.server";
import { SeriesIndex } from "./SeriesIndex";

export async function generateMetadata(): Promise<Metadata> {
  // The address of the site is not known while the image is built.
  await connection();
  const { siteName, shareImageUrl } = await loadPublicSiteSettings();
  return pageMetadata({
    title: `Chuỗi bài | ${siteName}`,
    description: `Các chuỗi bài viết trên ${siteName}, sắp theo thứ tự để đọc trọn một chủ đề.`,
    path: "/series",
    siteName,
    image: shareImageUrl,
  });
}

export default function Page() {
  return <SeriesIndex />;
}
