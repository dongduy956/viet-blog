import type { Metadata } from "next";
import { AccountSecurity } from "./AccountSecurity";

export const metadata: Metadata = { robots: { index: false } };

export default function Page() {
  return <AccountSecurity />;
}
