import type { Metadata } from "next";
import { ConfirmEmail } from "./ConfirmEmail";

export const metadata: Metadata = { robots: { index: false } };

export default function Page() {
  return <ConfirmEmail />;
}
