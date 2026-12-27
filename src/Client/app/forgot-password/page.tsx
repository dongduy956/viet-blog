"use client";

import { useLanguage } from "@/contexts/LanguageContext";

import React, { FormEvent, useState } from "react";
import Link from "next/link";
import { MailOutlined } from "@ant-design/icons";
import { message } from "antd";
import { PublicHeader } from "@/components/public/PublicHeader";
import { PublicFooter } from "@/components/public/PublicFooter";
import { getApiErrorMessage } from "@/libs/api";
import { useForgotPassword } from "@/services/authService";

export default function ForgotPasswordPage() {
  const { locale } = useLanguage();
  const text = (vi: string, en: string) => locale === "en" ? en : vi;
    const [email, setEmail] = useState("");
    const [sent, setSent] = useState(false);
    const { forgotPassword, isMutating } = useForgotPassword();

    const submit = async (event: FormEvent) => {
        event.preventDefault();
        try {
            await forgotPassword({ email: email.trim().toLowerCase() });
            setSent(true);
            message.success(text("Nếu email tồn tại, hướng dẫn đặt lại mật khẩu đã được gửi.", "If the email exists, reset instructions have been sent."));
        } catch (error) {
            message.error(locale === "en" ? "Unable to request a password reset. Please try again." : getApiErrorMessage(error, "Không thể gửi yêu cầu đặt lại mật khẩu"));
        }
    };

    return (
        <div className="min-h-screen bg-[#fafaf9] dark:bg-[#0c1015] text-slate-900 dark:text-slate-100 transition-colors">
            <PublicHeader />
            <main className="mx-auto max-w-lg px-4 py-14 sm:px-6">
                <section className="rounded-3xl border border-[#e6e9e7] bg-white p-5 sm:p-8 shadow-sm dark:border-[#1e2836] dark:bg-[#131922]">
                    <p className="text-xs font-bold uppercase tracking-[0.2em] text-[#235c52] dark:text-[#34d399]">{text("Khôi phục tài khoản", "Account recovery")}</p>
                    <h1 className="mt-2 text-2xl sm:text-3xl font-extrabold text-slate-900 dark:text-white">{text("Quên mật khẩu", "Forgot password")}</h1>
                    <p className="mt-3 text-sm leading-6 text-slate-500 dark:text-slate-400">{text("Nhập email đã đăng ký để nhận mã hoặc liên kết đặt lại mật khẩu.", "Enter your registered email to receive a reset code or link.")}</p>
                    {sent ? (
                        <div className="mt-6 rounded-2xl bg-[#235c52]/10 border border-[#235c52]/20 dark:border-emerald-800/40 p-5 text-sm leading-6 text-[#235c52] dark:bg-emerald-950/60 dark:text-emerald-200">
                            {text("Yêu cầu đã được tiếp nhận. Kiểm tra hộp thư và thư rác, sau đó mở liên kết trong email hoặc nhập mã tại trang đặt lại mật khẩu.", "Request received. Check your inbox and spam folder, then open the email link or enter the code on the reset page.")}
                            <div className="mt-4 flex flex-wrap gap-3">
                                <Link href={`/reset-password?email=${encodeURIComponent(email)}`} className="rounded-xl bg-[#235c52] hover:bg-[#1b4840] px-4 py-2 font-bold text-white no-underline transition-colors">{text("Nhập mã xác thực", "Enter verification code")}</Link>
                                <button type="button" onClick={() => setSent(false)} className="rounded-xl border border-[#235c52]/30 dark:border-emerald-700/60 px-4 py-2 font-bold text-slate-700 dark:text-slate-200 hover:bg-slate-50 dark:hover:bg-[#17202c] transition-colors cursor-pointer">{text("Gửi lại", "Try again")}</button>
                            </div>
                        </div>
                    ) : (
                        <form onSubmit={submit} className="mt-6 space-y-4">
                            <label className="block space-y-1.5 text-sm font-semibold text-slate-700 dark:text-slate-200">
                                <span>Email</span>
                                <div className="relative">
                                    <MailOutlined className="absolute left-4 top-1/2 -translate-y-1/2 text-slate-400" />
                                    <input type="email" value={email} onChange={(event) => setEmail(event.target.value)} required autoComplete="email" className="h-12 w-full rounded-xl border border-slate-200 dark:border-[#1e2836] bg-slate-50 dark:bg-[#17202c] pl-11 pr-4 text-slate-900 dark:text-slate-100 outline-none focus:border-[#235c52] dark:focus:border-[#34d399] transition-colors" />
                                </div>
                            </label>
                            <button type="submit" disabled={isMutating} className="h-12 w-full rounded-xl bg-[#235c52] hover:bg-[#1b4840] text-sm font-bold text-white disabled:opacity-50 transition-colors cursor-pointer">{isMutating ? text("Đang gửi...", "Sending...") : text("Gửi hướng dẫn", "Send instructions")}</button>
                        </form>
                    )}
                    <div className="mt-6 text-center"><Link href="/login" className="text-sm font-bold text-[#235c52] dark:text-[#34d399] hover:underline">{text("Quay lại đăng nhập", "Back to login")}</Link></div>
                </section>
            </main>
            <PublicFooter />
        </div>
    );
}
