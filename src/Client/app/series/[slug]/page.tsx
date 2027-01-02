import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { pageMetadata, plainExcerpt } from "@/libs/seo";
import { loadMediaUrl, loadSeriesBySlug } from "@/services/publicContent.server";
import { loadPublicSiteSettings } from "@/services/siteSettings.server";
import { SeriesPage } from "./SeriesPage";

type Props = { params: Promise<{ slug: string }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const result = await loadSeriesBySlug(decodeURIComponent((await params).slug));
  if (result.state !== "ok") return {};
  const series = result.value;
  const [{ siteName, defaultDescription, shareImageUrl }, image] = await Promise.all([loadPublicSiteSettings(), loadMediaUrl(series.coverMediaId)]);
  return pageMetadata({
    title: `${series.title} | ${siteName}`,
    description: plainExcerpt(series.description ?? "") || defaultDescription,
    path: `/series/${encodeURIComponent(series.slug)}`,
    siteName,
    image: image || shareImageUrl,
  });
}

export default async function Page({ params }: Props) {
  const slug = decodeURIComponent((await params).slug);
  const result = await loadSeriesBySlug(slug);
  if (result.state === "missing") notFound();
  return <SeriesPage slug={slug} initial={result.state === "ok" ? result.value : undefined} />;
}
