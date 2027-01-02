import type { Metadata } from "next";
import { pageMetadata } from "@/libs/seo";
import { loadCategories } from "@/services/publicContent.server";
import { loadPublicSiteSettings } from "@/services/siteSettings.server";
import { CategoryPage } from "./CategoryPage";

type Props = { params: Promise<{ slug: string }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const slug = decodeURIComponent((await params).slug);
  const [{ siteName, defaultDescription, shareImageUrl }, categories] = await Promise.all([loadPublicSiteSettings(), loadCategories()]);
  if (categories.state !== "ok") return {};
  const category = categories.value.find(item => item.slug === slug);
  if (!category) return { robots: { index: false } };
  return pageMetadata({
    title: `${category.name} | ${siteName}`,
    description: category.description || defaultDescription,
    path: `/categories/${encodeURIComponent(slug)}`,
    siteName,
    image: shareImageUrl,
  });
}

export default async function Page({ params }: Props) {
  return <CategoryPage slug={decodeURIComponent((await params).slug)} />;
}
