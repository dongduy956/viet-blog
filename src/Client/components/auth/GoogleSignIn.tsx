"use client";

import { useEffect, useRef, useState } from "react";
import { useTheme } from "@/contexts/ThemeContext";
import { useLanguage } from "@/contexts/LanguageContext";
import { accountErrorText } from "@/libs/accountMessages";
import { loginWithGoogle, type LoginResult } from "@/services/authService";
import { useSiteSettings } from "@/services/settingsService";

interface GoogleIdentity {
  initialize(options: { client_id: string; callback: (answer: { credential?: string }) => void }): void;
  renderButton(parent: HTMLElement, options: Record<string, string | number>): void;
}

const SCRIPT = "https://accounts.google.com/gsi/client";
const identity = () => (window as { google?: { accounts?: { id?: GoogleIdentity } } }).google?.accounts?.id;
let loading: Promise<void> | undefined;

function loadScript() {
  loading ??= new Promise<void>((resolve, reject) => {
    const script = document.createElement("script");
    script.src = SCRIPT;
    script.async = true;
    script.onload = () => resolve();
    script.onerror = () => {
      loading = undefined;
      script.remove();
      reject(new Error("The Google script did not load"));
    };
    document.head.append(script);
  });
  return loading;
}

/** Shows nothing, and asks nothing of Google, until an administrator has set a client ID. */
export function GoogleSignIn({ remember, onResult }: { remember: boolean; onResult: (result: LoginResult) => void }) {
  const { googleClientId } = useSiteSettings();
  const { isDark } = useTheme();
  const { locale, dict } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const holder = useRef<HTMLDivElement>(null);
  const [state, setState] = useState<"idle" | "checking" | "unavailable">("idle");
  const [error, setError] = useState("");

  async function signIn(credential?: string) {
    if (!credential) return;
    setState("checking");
    setError("");
    try {
      onResult(await loginWithGoogle(credential, remember));
      setState("idle");
    } catch (failure) {
      setState("idle");
      setError(accountErrorText(failure, locale, t("Không thể đăng nhập bằng Google. Vui lòng thử lại.", "Could not sign in with Google. Please try again.")));
    }
  }
  // Google keeps the first callback, which has to see the latest choices of the person.
  const latest = useRef(signIn);
  useEffect(() => { latest.current = signIn; });

  useEffect(() => {
    if (!googleClientId) return;
    let active = true;
    loadScript().then(() => {
      const google = identity();
      const element = holder.current;
      if (!active || !google || !element) return;
      google.initialize({ client_id: googleClientId, callback: answer => void latest.current(answer.credential) });
      element.replaceChildren();
      google.renderButton(element, {
        type: "standard", theme: isDark ? "filled_black" : "outline", size: "large", shape: "pill", text: "continue_with",
        locale, width: Math.min(400, Math.max(200, element.clientWidth)),
      });
    }).catch(() => { if (active) setState("unavailable"); });
    return () => { active = false; };
  }, [googleClientId, isDark, locale]);

  if (!googleClientId) return null;
  return (
    <div className="mt-6">
      <div className="flex items-center gap-3 text-[13px] text-text-secondary">
        <span aria-hidden className="h-px flex-1 bg-(--border-subtle)" />{t("hoặc", "or")}<span aria-hidden className="h-px flex-1 bg-(--border-subtle)" />
      </div>
      <div ref={holder} className="mt-4 flex min-h-11 justify-center [color-scheme:light]" />
      {state === "checking" && <p role="status" className="mt-2 text-center text-sm text-text-secondary">{dict.auth.processing}</p>}
      {state === "unavailable" && <p role="status" className="mt-2 text-center text-sm text-text-secondary">{t("Chưa tải được nút đăng nhập Google. Bạn vẫn có thể đăng nhập bằng mật khẩu.", "The Google button did not load. You can still sign in with your password.")}</p>}
      {error && <p role="alert" className="mt-2 text-center text-sm font-medium wrap-anywhere text-red-700 dark:text-red-300">{error}</p>}
    </div>
  );
}
