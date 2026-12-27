"use client";

import { useLanguage } from "@/contexts/LanguageContext";
import enUS from "antd/locale/en_US";
import viVN from "antd/locale/vi_VN";

import { Suspense, useState } from "react";
import { getApiErrorMessage } from "@/libs/api";
import { useResetPassword } from "@/services/authService";
import { getPasswordStrength, createResetPasswordPayload, type PasswordResetMode } from "@/services/passwordReset";
import { useTheme } from "@/contexts/ThemeContext";
import {
  ArrowLeftOutlined,
  CheckCircleFilled,
  LockOutlined,
  MailOutlined,
  SafetyCertificateOutlined,
} from "@ant-design/icons";
import { Alert, App, Button, ConfigProvider, Form, Input, Segmented, theme } from "antd";
import Link from "next/link";
import { useSearchParams } from "next/navigation";

interface ResetPasswordFormValues {
  email: string;
  code: string;
  newPassword: string;
  confirmPassword: string;
}

function ResetPasswordContent() {
  const { locale } = useLanguage();
  const text = (vi: string, en: string) => locale === "en" ? en : vi;
  const searchParams = useSearchParams();
  const { message } = App.useApp();
  const { isDark } = useTheme();
  const { resetPassword, isMutating } = useResetPassword();

  const token = searchParams.get("token")?.trim() || "";
  const initialEmail = searchParams.get("email")?.trim() || "";
  const [mode, setMode] = useState<PasswordResetMode>(token ? "link" : "code");
  const [completed, setCompleted] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [passwordValue, setPasswordValue] = useState("");
  const hasToken = Boolean(token);

  const onFinish = async (values: ResetPasswordFormValues) => {
    setErrorMessage(null);
    try {
      await resetPassword(
        createResetPasswordPayload({
          mode,
          email: values.email || initialEmail,
          token,
          code: values.code || "",
          newPassword: values.newPassword,
        })
      );
      setCompleted(true);
      message.success(text("Đặt lại mật khẩu thành công!", "Password reset successfully!"));
    } catch (error) {
      const msg = locale === "en" ? "Invalid or expired reset link or verification code. Please try again." : getApiErrorMessage(error, "Link hoặc mã xác thực không hợp lệ.");
      setErrorMessage(msg);
      message.error(msg);
    }
  };

  const passwordStrength = getPasswordStrength(passwordValue);

  return (
    <ConfigProvider
      locale={locale === "en" ? enUS : viVN}
      theme={{
        algorithm: isDark ? theme.darkAlgorithm : theme.defaultAlgorithm,
        token: {
          colorPrimary: "#235c52",
          borderRadius: 8,
          fontFamily: "var(--font-sans)",
          ...(isDark
            ? {
              colorBgContainer: "#131922",
              colorBgElevated: "#17202c",
              colorText: "#f8fafc",
              colorTextSecondary: "#94a3b8",
              colorBorder: "#1e2836",
            }
            : {
              colorBgContainer: "#ffffff",
              colorBorder: "#e6e9e7",
            }),
        },
      }}
    >
      <div className="min-h-screen flex items-center justify-center bg-[#fafaf9] dark:bg-[#0c1015] p-4 transition-colors duration-200">
        <div className="w-full min-w-0 max-w-md animate-fade-in">
          <div className="bg-white dark:bg-[#131922] border border-[#e6e9e7] dark:border-[#1e2836] rounded-2xl p-6 sm:p-8 shadow-sm relative transition-colors">
            <div className="text-center mb-7">
              <Link href="/" className="inline-flex items-center justify-center mb-3.5 group no-underline">
                <div className="w-12 h-12 bg-emerald-50 dark:bg-emerald-950/60 rounded-xl flex items-center justify-center text-[#235c52] shadow-2xs group-hover:scale-105 transition-transform">
                  <svg viewBox="0 0 36 36" fill="none" xmlns="http://www.w3.org/2000/svg" className="w-7 h-7">
                    <path d="M8.5 28C6.5 24 5.5 18 10 11C14.5 4 23 4.5 28 6.5C31.5 8 32.5 13 30 18C27 24 21 28 8.5 28Z" fill="#235c52" />
                    <path d="M8.5 28C13 25 18 20 22 13" stroke="#ffffff" strokeWidth="2" strokeLinecap="round" />
                    <path d="M17 26C19 23 23 20 27 19C29.5 18.5 30.5 16 30 14C29 10.5 24.5 11 22 13C18 16 15 21.5 17 26Z" fill="#52b788" opacity="0.9" />
                  </svg>
                </div>
              </Link>
              <h1 className="text-2xl font-bold tracking-tight text-slate-900 dark:text-white mb-2">
                {completed ? text("Mật khẩu đã được đổi", "Password changed") : text("Tạo mật khẩu mới", "Create a new password")}
              </h1>
              <p className="text-sm text-slate-500 dark:text-slate-400 leading-6">
                {completed
                  ? text("Bạn có thể đăng nhập lại bằng mật khẩu vừa tạo.", "You can now sign in with your new password.")
                  : text("Mật khẩu nên có ít nhất 8 ký tự và kết hợp chữ số, ký tự đặc biệt.", "Use at least 8 characters, including numbers and symbols.")}
              </p>
            </div>

            {/* Error Alert Banner */}
            {errorMessage && (
              <Alert
                type="error"
                showIcon
                closable
                onClose={() => setErrorMessage(null)}
                message={<span className="font-semibold text-xs leading-5">{errorMessage}</span>}
                className="!mb-6 !rounded-lg !border-rose-200 dark:!border-rose-900/50 !bg-rose-50/90 dark:!bg-rose-950/40 text-rose-800 dark:text-rose-200 animate-fade-in"
              />
            )}

            {completed ? (
              <div className="space-y-5 text-center">
                <div className="rounded-xl border border-emerald-100 dark:border-emerald-900/50 bg-emerald-50/80 dark:bg-emerald-950/30 p-6">
                  <CheckCircleFilled className="text-3xl text-emerald-500 mb-2" />
                  <p className="text-sm text-slate-600 dark:text-slate-300">
                    {text("Yêu cầu khôi phục mật khẩu đã được hoàn tất thành công.", "Your password has been reset successfully.")}
                  </p>
                </div>
                <Link
                  href="/login"
                  className="flex h-10 items-center justify-center rounded-lg bg-[#235c52] hover:bg-[#1b4840] text-sm font-medium text-white shadow-2xs hover:text-white no-underline transition-colors cursor-pointer"
                >{text("Đăng nhập độc giả", "Reader login")}</Link>
              </div>
            ) : (
              <>
                {hasToken && (
                  <Segmented
                    block
                    value={mode}
                    onChange={(value) => setMode(value as PasswordResetMode)}
                    options={[
                      { label: text("Dùng link email", "Use email link"), value: "link" },
                      { label: text("Nhập mã 6 số", "Enter 6-digit code"), value: "code" },
                    ]}
                    className="!mb-6"
                  />
                )}
                <Form<ResetPasswordFormValues>
                  layout="vertical"
                  onFinish={onFinish}
                  size="large"
                  requiredMark={false}
                  initialValues={{ email: initialEmail }}
                >
                  {mode === "code" && (
                    <>
                      <Form.Item
                        name="email"
                        label={
                          <span className="text-xs font-semibold text-slate-700 dark:text-slate-300 uppercase tracking-wider">
                            Email
                          </span>
                        }
                        rules={[
                          { required: true, message: text("Vui lòng nhập email", "Please enter your email") },
                          { type: "email", message: text("Email không đúng định dạng", "Enter a valid email") },
                        ]}
                      >
                        <Input
                          prefix={<MailOutlined className="text-slate-400 mr-2" />}
                          autoComplete="email"
                          placeholder="reader@example.com"
                          className="!bg-white dark:!bg-[#17202c] !border-slate-200 dark:!border-[#1e2836] rounded-lg !py-2 text-sm"
                          onChange={() => errorMessage && setErrorMessage(null)}
                        />
                      </Form.Item>
                      <Form.Item
                        name="code"
                        label={
                          <span className="text-xs font-semibold text-slate-700 dark:text-slate-300 uppercase tracking-wider">
                            {text("Mã xác thực", "Verification code")}
                          </span>
                        }
                        rules={[
                          { required: true, message: text("Vui lòng nhập mã xác thực", "Please enter the verification code") },
                          { pattern: /^\d{6}$/, message: text("Mã xác thực gồm đúng 6 chữ số", "Enter exactly 6 digits") },
                        ]}
                      >
                        <Input.OTP
                          length={6}
                          size="large"
                          className="w-full min-w-0 !gap-1 flex justify-between [&_input]:!min-w-0 [&_input]:!w-full [&_input]:!rounded-lg [&_input]:!h-11 [&_input]:!text-base [&_input]:!font-bold [&_input]:!bg-white dark:[&_input]:!bg-[#17202c] [&_input]:!border-slate-200 dark:[&_input]:!border-[#1e2836] [&_input:hover]:!border-[#235c52] dark:[&_input:hover]:!border-[#34d399] [&_input:focus]:!border-[#235c52] dark:[&_input:focus]:!border-[#34d399] [&_input]:!text-slate-900 dark:[&_input]:!text-slate-100"
                          onChange={() => errorMessage && setErrorMessage(null)}
                        />
                      </Form.Item>
                    </>
                  )}
                  <Form.Item
                    name="newPassword"
                    label={
                      <span className="text-xs font-semibold text-slate-700 dark:text-slate-300 uppercase tracking-wider">{text("Mật khẩu mới", "New password")}</span>
                    }
                    rules={[
                      { required: true, message: text("Vui lòng nhập mật khẩu mới", "Please enter a new password") },
                      { min: 8, message: text("Mật khẩu cần ít nhất 8 ký tự", "Password must contain at least 8 characters") },
                    ]}
                    hasFeedback
                  >
                    <Input.Password
                      prefix={<LockOutlined className="text-slate-400 mr-2" />}
                      autoComplete="new-password"
                      placeholder={text("Ít nhất 8 ký tự", "At least 8 characters")}
                      className="!bg-white dark:!bg-[#17202c] !border-slate-200 dark:!border-[#1e2836] hover:!border-[#235c52] dark:hover:!border-[#34d399] rounded-lg !py-2 text-sm"
                      onChange={(e) => setPasswordValue(e.target.value)}
                    />
                  </Form.Item>

                  {/* Password Strength Meter */}
                  {passwordValue && (
                    <div className="space-y-1.5 -mt-3 mb-5 px-1 animate-fade-in">
                      <div className="flex items-center justify-between text-[11px]">
                        <span className="text-slate-500 dark:text-slate-400">{text("Độ mạnh mật khẩu", "Password strength")}</span>
                        <span className="font-bold" style={{ color: passwordStrength.color }}>
                          {locale === "en" ? ["", "Very weak", "Weak", "Fair", "Strong"][passwordStrength.score] : passwordStrength.label}
                        </span>
                      </div>
                      <div className="grid grid-cols-4 gap-1.5 h-1.5">
                        {[1, 2, 3, 4].map((level) => (
                          <div
                            key={level}
                            className="rounded-full transition-all duration-300"
                            style={{
                              backgroundColor:
                                level <= passwordStrength.score
                                  ? passwordStrength.color
                                  : isDark
                                    ? "#1e2836"
                                    : "#e2e8f0",
                            }}
                          />
                        ))}
                      </div>
                    </div>
                  )}

                  <Form.Item
                    name="confirmPassword"
                    dependencies={["newPassword"]}
                    label={
                      <span className="text-xs font-semibold text-slate-700 dark:text-slate-300 uppercase tracking-wider">{text("Nhập lại mật khẩu", "Confirm password")}</span>
                    }
                    rules={[
                      { required: true, message: text("Vui lòng nhập lại mật khẩu", "Please confirm your password") },
                      ({ getFieldValue }) => ({
                        validator(_, value) {
                          return !value || getFieldValue("newPassword") === value
                            ? Promise.resolve()
                            : Promise.reject(new Error(text("Mật khẩu nhập lại không khớp", "Passwords do not match")));
                        },
                      }),
                    ]}
                    hasFeedback
                  >
                    <Input.Password
                      prefix={<SafetyCertificateOutlined className="text-slate-400 mr-2" />}
                      autoComplete="new-password"
                      placeholder={text("Nhập lại mật khẩu mới", "Confirm your new password")}
                      className="!bg-white dark:!bg-[#17202c] !border-slate-200 dark:!border-[#1e2836] hover:!border-[#235c52] dark:hover:!border-[#34d399] rounded-lg !py-2 text-sm"
                    />
                  </Form.Item>

                  <Button
                    type="primary"
                    htmlType="submit"
                    block
                    loading={isMutating}
                    className="!bg-[#235c52] hover:!bg-[#1b4840] !border-0 rounded-lg !h-10 font-medium text-sm shadow-2xs transition-colors cursor-pointer text-white"
                  >
                    {text("Đổi mật khẩu", "Change password")}
                  </Button>
                </Form>
              </>
            )}

            <div className="pt-6 mt-6 border-t border-slate-100 dark:border-[#1e2836] flex flex-wrap gap-3 items-center justify-between text-[11px] text-slate-500 dark:text-slate-400">
              <span className="flex items-center gap-1.5 font-medium">
                <SafetyCertificateOutlined className="text-emerald-500" />{text("Mã hết hạn sau 10 phút", "Code expires after 10 minutes")}</span>
              <Link
                href="/login"
                className="font-semibold text-slate-600 dark:text-slate-300 hover:text-[#235c52] dark:hover:text-[#34d399] no-underline transition-colors flex items-center gap-1"
              >
                <ArrowLeftOutlined />{text("Về đăng nhập", "Back to login")}</Link>
            </div>
          </div>
        </div>
      </div>
    </ConfigProvider>
  );
}

export default function ResetPasswordPage() {
  return (
    <App>
      <Suspense fallback={<div className="min-h-screen bg-[#fafaf9] dark:bg-[#0c1015]" />}>
        <ResetPasswordContent />
      </Suspense>
    </App>
  );
}
