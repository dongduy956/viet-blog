import type { Metadata } from "next";
import { plainExcerpt, pageMetadata } from "@/libs/seo";
import { loadAuthor } from "@/services/publicContent.server";
import { loadPublicSiteSettings } from "@/services/siteSettings.server";
import { AuthorPage } from "./AuthorPage";

type Props = { params: Promise<{ id: string }> };

export async function generateMetadata({ params }: Props): Promise<Metadata> {
  const id = decodeURIComponent((await params).id);
  const [{ siteName, defaultDescription, shareImageUrl }, author] = await Promise.all([loadPublicSiteSettings(), loadAuthor(id)]);
  if (author.state !== "ok") return author.state === "missing" ? { robots: { index: false } } : {};
  const { displayName, username, bio, avatarUrl } = author.value;
  return pageMetadata({
    title: `${displayName || username} | ${siteName}`,
    description: plainExcerpt(bio || "") || defaultDescription,
    // Names and IDs open the same page. The ID never changes.
    path: `/authors/${author.value.id}`,
    siteName,
    image: avatarUrl || shareImageUrl,
  });
}

export default async function Page({ params }: Props) {
  return <AuthorPage id={decodeURIComponent((await params).id)} />;
}
