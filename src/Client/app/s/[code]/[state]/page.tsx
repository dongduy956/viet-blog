import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { SHORT_LINK_PAGES, type ShortLinkPage } from "@/services/shortLink.server";
import { ShortLinkNotice } from "./ShortLinkNotice";

export const metadata: Metadata = {
  title: "Link rút gọn",
  description: "Trang mở link rút gọn.",
  robots: { index: false, follow: false },
};

/** Only reached through proxy.ts, which decides the state and the status code. */
export default async function ShortLinkPage({ params }: { params: Promise<{ code: string; state: string }> }) {
  const { code, state } = await params;
  if (!(state in SHORT_LINK_PAGES)) notFound();
  return <ShortLinkNotice code={code} state={state as ShortLinkPage} />;
}
