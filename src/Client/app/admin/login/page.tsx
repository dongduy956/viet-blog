"use client";

import { Suspense, useEffect, useState } from "react";
import { ApiError } from "@/libs/api";
import { accountErrorText } from "@/libs/accountMessages";
import { GoogleSignIn } from "@/components/auth/GoogleSignIn";
import { TwoFactorForm } from "@/components/auth/TwoFactorForm";
import { getLocalReturnUrl, useLogin, useRequestLoginOtp, type LoginResult } from "@/services/authService";
import {
  ArrowLeftOutlined,
  ArrowRightOutlined,
  LockOutlined,
  MailOutlined,
  MoonOutlined,
  SafetyCertificateOutlined,
  SunOutlined,
  UserOutlined,
} from "@ant-design/icons";
import { App, Button, Checkbox, ConfigProvider, Form, Input, Segmented, Tooltip, theme } from "antd";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { SiteMark } from "@/components/common/SiteMark";
import { useSiteSettings } from "@/services/settingsService";
import { useLanguage } from "@/contexts/LanguageContext";
import { useTheme } from "@/contexts/ThemeContext";
import { LoginFormValues } from "../types";

function LoginFormContent() {
  const router = useRouter();
  const searchParams = useSearchParams();
  const { message } = App.useApp();
  const returnUrl = getLocalReturnUrl(searchParams.get("returnUrl"), "/admin");

  const { isDark, toggleTheme } = useTheme();
  const { locale, dict, toggleLocale } = useLanguage();
  const { siteName, registrationEnabled } = useSiteSettings();
  const isVi = locale === "vi";

  const { login, isMutating } = useLogin();
  const { requestLoginOtp, isMutating: isSendingOtp } = useRequestLoginOtp();
  const [mode, setMode] = useState<"password" | "otp">("password");
  const [form] = Form.useForm<LoginFormValues>();
  const remember = Form.useWatch("remember", form) ?? true;
  const [pending, setPending] = useState<{ ticket: string; remember: boolean }>();

  useEffect(() => {
    if (searchParams.get("registered") !== "1") return;
    const username = searchParams.get("username");
    if (username) form.setFieldValue("username", username);
    if (searchParams.get("avatarFailed") === "1") {
      message.warning(
        isVi
          ? "Tài khoản đã được tạo nhưng không thể tải ảnh đại diện. Bạn có thể đăng nhập ngay."
          : "Your account was created, but the avatar could not be uploaded. You can sign in now.",
      );
    } else {
      message.success(
        isVi
          ? "Đăng ký thành công. Bạn có thể đăng nhập ngay!"
          : "Registration succeeded. You can sign in now.",
      );
    }
  }, [form, isVi, message, searchParams]);

  const sendOtp = async () => {
    try {
      await form.validateFields(["username"]);
      await requestLoginOtp({ email: form.getFieldValue("username").trim() });
      message.success(
        isVi
          ? "Nếu email tồn tại, mã đăng nhập đã được gửi. Mã có hiệu lực 10 phút."
          : "If the email exists, a sign-in code has been sent. It expires in 10 minutes.",
      );
    } catch (err) {
      if (err instanceof ApiError) {
        message.error(
          err.body.errors?.[0] ||
            (isVi ? "Không thể gửi mã. Vui lòng thử lại." : "Unable to send code. Please try again."),
        );
      }
    }
  };

  const signedIn = () => {
    message.success(
      isVi ? "Đăng nhập thành công! Đang chuyển hướng..." : "Signed in successfully. Redirecting...",
    );
    router.replace(returnUrl);
  };

  const continueLogin = (result: LoginResult, keep: boolean) => {
    if (result.twoFactorTicket) setPending({ ticket: result.twoFactorTicket, remember: keep });
    else signedIn();
  };

  const onFinish = async (values: LoginFormValues) => {
    try {
      const result = await login(
        mode === "otp"
          ? { username: values.username.trim(), mode, code: values.code }
          : { username: values.username, password: values.password, mode },
        values.remember,
      );
      continueLogin(result, values.remember);
    } catch (err) {
      if (err instanceof ApiError) {
        message.error(
          accountErrorText(err, locale, isVi ? "Thông tin đăng nhập không chính xác." : "Invalid sign-in credentials."),
        );
      } else {
        message.error(
          isVi
            ? "Không thể kết nối tới máy chủ. Vui lòng thử lại."
            : "Unable to connect to the server. Please try again.",
        );
      }
    }
  };

  return (
    <ConfigProvider
      theme={{
        algorithm: isDark ? theme.darkAlgorithm : theme.defaultAlgorithm,
        token: {
          colorPrimary: isDark ? "#2a6f63" : "#235c52",
          borderRadius: 8,
          fontFamily: "var(--font-sans)",
          ...(isDark
            ? {
                colorBgContainer: "#131922",
                colorBgElevated: "#18202b",
                colorText: "#f8fafc",
                colorTextSecondary: "#94a3b8",
                colorBorder: "#1e2836",
              }
            : {
                colorBgContainer: "#ffffff",
                colorBgElevated: "#ffffff",
                colorText: "#0f172a",
                colorTextSecondary: "#475569",
                colorBorder: "#e6e9e7",
              }),
        },
      }}
    >
      <div className="min-h-screen flex flex-col justify-center bg-[#fafaf9] dark:bg-[#0c1015] px-4 py-6 transition-colors duration-200">
        <div className="w-full max-w-md mx-auto">
          {/* Compact Corner Controls */}
          <header className="flex items-center justify-between gap-3 mb-4">
            <Link
              href="/"
              className="inline-flex items-center gap-2 min-h-[44px] sm:min-h-[36px] px-1 rounded-lg text-[var(--foreground)] hover:text-[#235c52] dark:hover:text-[#34d399] transition-colors no-underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
            >
              <span className="w-7 h-7 rounded-lg bg-[#eef5f3] dark:bg-[rgba(42,111,99,0.18)] flex items-center justify-center flex-shrink-0">
                <SiteMark className="w-4 h-4" />
              </span>
              <span className="text-sm font-semibold tracking-tight">{siteName}</span>
              <span className="text-xs text-[var(--text-secondary)] hidden sm:inline">
                · {dict.admin.portalTitle}
              </span>
            </Link>

            <div className="flex items-center gap-1.5">
              <Tooltip title={isVi ? dict.admin.languageEn : dict.admin.languageVi}>
                <button
                  type="button"
                  onClick={toggleLocale}
                  aria-label={isVi ? dict.admin.languageEn : dict.admin.languageVi}
                  className="min-w-[44px] min-h-[44px] sm:min-w-[36px] sm:min-h-[36px] sm:h-9 px-2.5 rounded-lg flex items-center justify-center text-[11px] font-semibold uppercase tracking-wider text-[var(--foreground)] hover:text-[#235c52] dark:hover:text-[#34d399] bg-[var(--surface-card)] hover:bg-[var(--surface-muted)] border border-[var(--border-subtle)] transition-colors cursor-pointer focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                >
                  {isVi ? "VI" : "EN"}
                </button>
              </Tooltip>

              <Tooltip title={isDark ? dict.admin.toggleThemeLight : dict.admin.toggleThemeDark}>
                <button
                  type="button"
                  onClick={toggleTheme}
                  aria-label={isDark ? dict.admin.toggleThemeLight : dict.admin.toggleThemeDark}
                  className="min-w-[44px] min-h-[44px] sm:min-w-[36px] sm:min-h-[36px] sm:w-9 sm:h-9 rounded-lg flex items-center justify-center text-[var(--text-secondary)] hover:text-[#235c52] dark:hover:text-[#34d399] bg-[var(--surface-card)] hover:bg-[var(--surface-muted)] border border-[var(--border-subtle)] transition-colors cursor-pointer focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                >
                  {isDark ? (
                    <SunOutlined className="text-sm text-amber-400" />
                  ) : (
                    <MoonOutlined className="text-sm text-[#235c52]" />
                  )}
                </button>
              </Tooltip>
            </div>
          </header>

          {/* Editorial Auth Card */}
          <main className="admin-auth bg-[var(--surface-card)] border border-[var(--border-subtle)] rounded-2xl p-5 sm:p-8 shadow-sm">
            {pending ? (
              <TwoFactorForm ticket={pending.ticket} remember={pending.remember} onDone={signedIn} onBack={() => setPending(undefined)} />
            ) : (<>
            <div className="text-center mb-6">
              <div className="w-11 h-11 mx-auto mb-3 rounded-xl bg-[#eef5f3] dark:bg-[rgba(42,111,99,0.18)] flex items-center justify-center">
                <SiteMark className="w-6 h-6" />
              </div>
              <h1 className="text-2xl font-bold tracking-tight text-[var(--foreground)] mb-1">
                {dict.adminAuth.loginTitle}
              </h1>
              <p className="text-[13px] text-[var(--text-secondary)] leading-relaxed">
                {dict.adminAuth.loginSubtitle}
              </p>
            </div>

            <Form<LoginFormValues>
              form={form}
              name="admin_login"
              layout="vertical"
              initialValues={{ remember: true }}
              onFinish={onFinish}
              size="large"
              requiredMark={false}
            >
              <Segmented
                block
                className="!mb-5"
                value={mode}
                onChange={(value) => {
                  setMode(value as "password" | "otp");
                  form.setFieldsValue({
                    password: undefined,
                    code: undefined,
                    username: undefined,
                  });
                }}
                options={[
                  { label: isVi ? "Mật khẩu" : "Password", value: "password" },
                  { label: isVi ? "Mã OTP" : "OTP Code", value: "otp" },
                ]}
              />

              <Form.Item
                name="username"
                label={
                  <span className="text-xs font-medium text-[var(--foreground)]">
                    {mode === "otp" ? "Email" : dict.adminAuth.usernameOrEmail}
                  </span>
                }
                rules={[
                  {
                    required: true,
                    message:
                      mode === "otp"
                        ? isVi
                          ? "Vui lòng nhập email"
                          : "Please enter your email"
                        : isVi
                          ? "Vui lòng nhập email hoặc tên đăng nhập"
                          : "Please enter your email or username",
                  },
                  ...(mode === "otp"
                    ? [
                        {
                          type: "email" as const,
                          message: isVi ? "Email không hợp lệ" : "Please enter a valid email",
                        },
                      ]
                    : []),
                ]}
              >
                <Input
                  prefix={
                    mode === "otp" ? (
                      <MailOutlined className="text-[var(--text-secondary)] mr-1.5" />
                    ) : (
                      <UserOutlined className="text-[var(--text-secondary)] mr-1.5" />
                    )
                  }
                  placeholder={dict.adminAuth.usernameOrEmailPlaceholder}
                  autoComplete={mode === "otp" ? "email" : "username"}
                  className="!bg-[var(--surface-card)] !border-[var(--border-subtle)] hover:!border-[#235c52] dark:hover:!border-[#34d399] focus:!border-[#235c52] dark:focus:!border-[#34d399] !text-[var(--foreground)] rounded-lg text-sm"
                />
              </Form.Item>

              {mode === "password" ? (
                <Form.Item
                  name="password"
                  label={
                    <span className="text-xs font-medium text-[var(--foreground)]">
                      {dict.adminAuth.passwordLabel}
                    </span>
                  }
                  rules={[
                    {
                      required: true,
                      message: isVi ? "Vui lòng nhập mật khẩu" : "Please enter your password",
                    },
                  ]}
                >
                  <Input.Password
                    prefix={<LockOutlined className="text-[var(--text-secondary)] mr-1.5" />}
                    placeholder="••••••••"
                    autoComplete="current-password"
                    className="!bg-[var(--surface-card)] !border-[var(--border-subtle)] hover:!border-[#235c52] dark:hover:!border-[#34d399] focus:!border-[#235c52] dark:focus:!border-[#34d399] !text-[var(--foreground)] rounded-lg text-sm"
                  />
                </Form.Item>
              ) : (
                <>
                  <Form.Item
                    name="code"
                    label={
                      <span className="text-xs font-medium text-[var(--foreground)]">
                        {isVi ? "Mã xác thực OTP" : "OTP Verification Code"}
                      </span>
                    }
                    rules={[
                      {
                        required: true,
                        message: isVi ? "Vui lòng nhập mã OTP" : "Please enter the OTP code",
                      },
                      {
                        pattern: /^\d{6}$/,
                        message: isVi ? "Mã OTP gồm 6 chữ số" : "OTP must be 6 digits",
                      },
                    ]}
                  >
                    <Input
                      inputMode="numeric"
                      maxLength={6}
                      placeholder="000000"
                      className="rounded-lg tabular-nums !bg-[var(--surface-card)] !border-[var(--border-subtle)] hover:!border-[#235c52] dark:hover:!border-[#34d399] !text-[var(--foreground)]"
                    />
                  </Form.Item>
                  <div className="mb-4">
                    <Button
                      type="link"
                      className="!px-0 !min-h-[44px] sm:!min-h-[36px] !text-xs !font-medium !text-[#235c52] dark:!text-[#34d399]"
                      loading={isSendingOtp}
                      onClick={sendOtp}
                    >
                      {isVi ? "Gửi mã đăng nhập qua email" : "Send sign-in code via email"}
                    </Button>
                  </div>
                </>
              )}

              <div className="flex items-center justify-between gap-2 mb-5 text-xs">
                <Form.Item name="remember" valuePropName="checked" noStyle>
                  <Checkbox className="text-[var(--text-secondary)]">
                    {isVi ? "Ghi nhớ đăng nhập" : "Remember me"}
                  </Checkbox>
                </Form.Item>
                <Link
                  href="/admin/forgot-password"
                  className="inline-flex items-center min-h-[44px] sm:min-h-[36px] px-1 rounded-md text-[#235c52] dark:text-[#34d399] hover:underline font-medium no-underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                >
                  {dict.adminAuth.forgotPasswordLink}
                </Link>
              </div>

              <Form.Item className="!mb-4">
                <Button
                  type="primary"
                  htmlType="submit"
                  block
                  loading={isMutating}
                  className="!bg-[#235c52] hover:!bg-[#1b4941] dark:!bg-[#2a6f63] dark:hover:!bg-[#358376] !border-0 rounded-lg !h-11 sm:!h-10 font-medium text-sm flex items-center justify-center gap-2 transition-colors cursor-pointer text-white focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                >
                  <span>{dict.adminAuth.loginButton}</span>
                  <ArrowRightOutlined />
                </Button>
              </Form.Item>

              {registrationEnabled && (
                <div className="text-center text-[13px] text-[var(--text-secondary)]">
                  {dict.adminAuth.needAccount}{" "}
                  <Link
                    href="/admin/register"
                    className="inline-flex items-center min-h-[44px] sm:min-h-[36px] px-1 rounded-md text-[#235c52] dark:text-[#34d399] hover:underline font-semibold no-underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                  >
                    {dict.adminAuth.registerButton}
                  </Link>
                </div>
              )}
            </Form>
            <GoogleSignIn remember={remember} onResult={(result) => continueLogin(result, remember)} />
            </>)}

            <div className="pt-4 mt-4 border-t border-[var(--border-subtle)] flex items-center justify-between gap-2 text-xs text-[var(--text-secondary)]">
              <span className="flex items-center gap-1.5">
                <SafetyCertificateOutlined className="text-[#235c52] dark:text-[#34d399]" />
                <span>{isVi ? "Phiên đăng nhập bảo mật" : "Secure session"}</span>
              </span>
              <Link
                href="/"
                className="inline-flex items-center gap-1.5 min-h-[44px] sm:min-h-[36px] px-1 rounded-md text-[var(--text-secondary)] hover:text-[#235c52] dark:hover:text-[#34d399] font-medium transition-colors no-underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
              >
                <ArrowLeftOutlined className="text-[11px]" />
                <span>{dict.adminAuth.goHome}</span>
              </Link>
            </div>
          </main>
        </div>
      </div>
    </ConfigProvider>
  );
}

export default function LoginPage() {
  return (
    <Suspense fallback={<div className="min-h-screen bg-[#fafaf9] dark:bg-[#0c1015]" />}>
      <LoginFormContent />
    </Suspense>
  );
}
