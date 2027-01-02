import type { Metadata } from "next";
import { ConfirmSubscription } from "./ConfirmSubscription";

export const metadata: Metadata = { robots: { index: false } };

export default function Page() {
  return <ConfirmSubscription />;
}
