import type { Metadata } from "next";
import { Unsubscribe } from "./Unsubscribe";

export const metadata: Metadata = { robots: { index: false } };

export default function Page() {
  return <Unsubscribe />;
}
