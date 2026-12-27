"use client";

import { useEffect, useState } from "react";
import { getApiErrorMessage } from "@/libs/api";
import { useForgotPassword, useResetPassword } from "@/services/authService";
import { createForgotPasswordPayload, createResetPasswordPayload } from "@/services/passwordReset";
import { useLanguage } from "@/contexts/LanguageContext";
import { useTheme } from "@/contexts/ThemeContext";
import {
  ArrowLeftOutlined,
  ArrowRightOutlined,
  CheckCircleFilled,
  EditOutlined,
  KeyOutlined,
  LockOutlined,
  MailOutlined,
  MoonOutlined,
  ReloadOutlined,
  SafetyCertificateOutlined,
  SunOutlined,
} from "@ant-design/icons";
import { Alert, App, Button, ConfigProvider, Form, Input, Tooltip, theme } from "antd";
import Link from "next/link";
import { useRouter } from "next/navigation";

interface ForgotPasswordFormValues {
  email: string;
}

interface ResetPasswordStepFormValues {
  code: string;
  newPassword: string;
  confirmPassword: string;
}

function VietBlogLeafMark({ className = "w-5 h-5" }: { className?: string }) {
  return (
    <svg
      viewBox="0 0 36 36"
      fill="none"
      xmlns="http://www.w3.org/2000/svg"
      className={className}
      aria-hidden="true"
    >
      <path
        d="M8.5 28C6.5 24 5.5 18 10 11C14.5 4 23 4.5 28 6.5C31.5 8 32.5 13 30 18C27 24 21 28 8.5 28Z"
        fill="#235c52"
      />
      <path
        d="M8.5 28C13 25 18 20 22 13"
        stroke="#ffffff"
        strokeWidth="2"
        strokeLinecap="round"
      />
      <path
        d="M17 26C19 23 23 20 27 19C29.5 18.5 30.5 16 30 14C29 10.5 24.5 11 22 13C18 16 15 21.5 17 26Z"
        fill="#34d399"
        opacity="0.9"
      />
    </svg>
  );
}

function getPasswordStrength(
  password: string,
  isVi: boolean,
): { score: number; label: string; color: string } {
  if (!password) return { score: 0, label: "", color: "" };
  let score = 0;
  if (password.length >= 8) score++;
  if (/[a-z]/.test(password) && /[A-Z]/.test(password)) score++;
  if (/\d/.test(password)) score++;
  if (/[^A-Za-z0-9]/.test(password)) score++;

  switch (score) {
    case 0:
    case 1:
      return { score: 1, label: isVi ? "Rất yếu" : "Very weak", color: "#f43f5e" };
    case 2:
      return { score: 2, label: isVi ? "Yếu" : "Weak", color: "#f97316" };
    case 3:
      return { score: 3, label: isVi ? "Khá" : "Fair", color: "#eab308" };
    case 4:
    default:
      return { score: 4, label: isVi ? "Mạnh" : "Strong", color: "#10b981" };
  }
}

export default function ForgotPasswordPage() {
  const router = useRouter();
  const { message } = App.useApp();
  const { isDark, toggleTheme } = useTheme();
  const { locale, dict, toggleLocale } = useLanguage();
  const isVi = locale === "vi";

  const { forgotPassword, isMutating: isSendingEmail } = useForgotPassword();
  const { resetPassword, isMutating: isResettingPassword } = useResetPassword();

  const [step, setStep] = useState<0 | 1 | 2>(0);
  const [email, setEmail] = useState("");
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [countdown, setCountdown] = useState(0);
  const [redirectCount, setRedirectCount] = useState(5);
  const [passwordValue, setPasswordValue] = useState("");

  const [emailForm] = Form.useForm<ForgotPasswordFormValues>();
  const [resetForm] = Form.useForm<ResetPasswordStepFormValues>();

  useEffect(() => {
    if (countdown <= 0) return;
    const timer = setInterval(() => {
      setCountdown((prev) => (prev > 0 ? prev - 1 : 0));
    }, 1000);
    return () => clearInterval(timer);
  }, [countdown]);

  useEffect(() => {
    if (step !== 2) return;
    const timer = setInterval(() => {
      setRedirectCount((prev) => {
        if (prev <= 1) {
          clearInterval(timer);
          router.push("/admin/login");
          return 0;
        }
        return prev - 1;
      });
    }, 1000);
    return () => clearInterval(timer);
  }, [step, router]);

  const onEmailSubmit = async (values: ForgotPasswordFormValues) => {
    setErrorMessage(null);
    try {
      const payload = createForgotPasswordPayload(values.email);
      await forgotPassword(payload);
      setEmail(payload.email);
      setCountdown(60);
      message.success(
        isVi
          ? "Mã xác thực đã được gửi về email của bạn."
          : "A verification code has been sent to your email.",
      );
      setStep(1);
    } catch (error) {
      const msg = getApiErrorMessage(
        error,
        isVi
          ? "Không thể gửi yêu cầu đặt lại mật khẩu."
          : "Unable to submit password reset request.",
      );
      setErrorMessage(msg);
      message.error(msg);
    }
  };

  const handleResendOtp = async () => {
    if (countdown > 0 || isSendingEmail || !email) return;
    setErrorMessage(null);
    try {
      await forgotPassword(createForgotPasswordPayload(email));
      setCountdown(60);
      message.success(
        isVi
          ? "Đã gửi lại mã xác thực mới tới email của bạn."
          : "A new verification code has been sent to your email.",
      );
    } catch (error) {
      const msg = getApiErrorMessage(
        error,
        isVi ? "Không thể gửi lại mã xác thực." : "Unable to resend verification code.",
      );
      setErrorMessage(msg);
      message.error(msg);
    }
  };

  const onResetSubmit = async (values: ResetPasswordStepFormValues) => {
    setErrorMessage(null);
    try {
      const payload = createResetPasswordPayload({
        mode: "code",
        email,
        token: "",
        code: values.code.trim(),
        newPassword: values.newPassword,
      });
      await resetPassword(payload);
      message.success(
        isVi ? "Đặt lại mật khẩu thành công!" : "Password reset successfully.",
      );
      setStep(2);
    } catch (error) {
      const msg = getApiErrorMessage(
        error,
        isVi
          ? "Mã xác thực không hợp lệ hoặc đã hết hạn."
          : "Verification code is invalid or expired.",
      );
      setErrorMessage(msg);
      message.error(msg);
    }
  };

  const passwordStrength = getPasswordStrength(passwordValue, isVi);

  const steps = [
    { idx: 0, label: "Email" },
    { idx: 1, label: isVi ? "OTP & Mật khẩu" : "OTP & Password" },
    { idx: 2, label: isVi ? "Hoàn tất" : "Done" },
  ];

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
        <div className="w-full max-w-lg mx-auto">
          {/* Compact Corner Controls */}
          <header className="flex items-center justify-between gap-3 mb-4">
            <Link
              href="/"
              className="inline-flex items-center gap-2 min-h-[44px] sm:min-h-[36px] px-1 rounded-lg text-[var(--foreground)] hover:text-[#235c52] dark:hover:text-[#34d399] transition-colors no-underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
            >
              <span className="w-7 h-7 rounded-lg bg-[#eef5f3] dark:bg-[rgba(42,111,99,0.18)] flex items-center justify-center flex-shrink-0">
                <VietBlogLeafMark className="w-4 h-4" />
              </span>
              <span className="text-sm font-semibold tracking-tight">VietBlog</span>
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
          <main className="admin-auth bg-[var(--surface-card)] border border-[var(--border-subtle)] rounded-2xl p-5 sm:p-8 shadow-sm transition-colors">
            {/* Stepper Progress Bar */}
            <div className="flex items-center justify-between mb-6 pb-4 border-b border-[var(--border-subtle)]">
              {steps.map((s, i, arr) => {
                const isActive = step === s.idx;
                const isCompleted = step > s.idx;
                return (
                  <div key={s.idx} className="flex items-center flex-1 last:flex-none">
                    <div className="flex items-center gap-2">
                      <div
                        className={`w-7 h-7 rounded-full flex items-center justify-center text-xs font-semibold tabular-nums transition-colors ${
                          isCompleted || isActive
                            ? "bg-[#235c52] dark:bg-[#2a6f63] text-white"
                            : "bg-[var(--surface-muted)] text-[var(--text-secondary)] border border-[var(--border-subtle)]"
                        }`}
                      >
                        {isCompleted ? <CheckCircleFilled className="text-xs" /> : s.idx + 1}
                      </div>
                      <span
                        className={`text-xs font-medium hidden sm:inline transition-colors ${
                          isActive
                            ? "text-[var(--foreground)] font-semibold"
                            : isCompleted
                              ? "text-[#235c52] dark:text-[#34d399]"
                              : "text-[var(--text-secondary)]"
                        }`}
                      >
                        {s.label}
                      </span>
                    </div>
                    {i < arr.length - 1 && (
                      <div
                        className={`h-px flex-1 mx-3 transition-colors ${
                          step > s.idx
                            ? "bg-[#235c52] dark:bg-[#34d399]"
                            : "bg-[var(--border-subtle)]"
                        }`}
                      />
                    )}
                  </div>
                );
              })}
            </div>

            {/* Header Titles */}
            <div className="text-center mb-6">
              <div className="w-11 h-11 mx-auto mb-3 rounded-xl bg-[#eef5f3] dark:bg-[rgba(42,111,99,0.18)] flex items-center justify-center">
                <VietBlogLeafMark className="w-6 h-6" />
              </div>
              <h1 className="text-2xl font-bold tracking-tight text-[var(--foreground)] mb-1">
                {step === 0 && dict.adminAuth.forgotTitle}
                {step === 1 &&
                  (isVi ? "Xác thực & Đặt mật khẩu mới" : "Verify & Set New Password")}
                {step === 2 &&
                  (isVi ? "Đặt lại mật khẩu thành công" : "Password Reset Complete")}
              </h1>
              <p className="text-[13px] text-[var(--text-secondary)] leading-relaxed max-w-sm mx-auto">
                {step === 0 && dict.adminAuth.forgotSubtitle}
                {step === 1 &&
                  (isVi
                    ? "Nhập mã OTP 6 chữ số đã gửi tới email của bạn và thiết lập mật khẩu mới."
                    : "Enter the 6-digit OTP code sent to your email and choose a new password.")}
                {step === 2 &&
                  (isVi
                    ? "Mật khẩu của bạn đã được cập nhật an toàn. Bạn có thể đăng nhập ngay."
                    : "Your password has been updated securely. You can sign in now.")}
              </p>
            </div>

            {/* Inline Error Alert Banner */}
            {errorMessage && (
              <Alert
                type="error"
                showIcon
                closable
                onClose={() => setErrorMessage(null)}
                message={<span className="font-medium text-xs leading-5">{errorMessage}</span>}
                className="!mb-5 !rounded-lg !border-rose-200 dark:!border-rose-900/60 !bg-rose-50 dark:!bg-rose-950/40 text-rose-800 dark:text-rose-200"
              />
            )}

            {/* STEP 0: Enter email */}
            {step === 0 && (
              <Form<ForgotPasswordFormValues>
                form={emailForm}
                layout="vertical"
                onFinish={onEmailSubmit}
                size="large"
                requiredMark={false}
                initialValues={{ email }}
              >
                <Form.Item
                  name="email"
                  label={
                    <span className="text-xs font-medium text-[var(--foreground)]">
                      {dict.adminUsers.emailLabel}
                    </span>
                  }
                  rules={[
                    {
                      required: true,
                      message: isVi ? "Vui lòng nhập địa chỉ email" : "Please enter your email address",
                    },
                    {
                      type: "email",
                      message: dict.adminUsers.emailInvalid,
                    },
                  ]}
                >
                  <Input
                    prefix={<MailOutlined className="text-[var(--text-secondary)] mr-1.5" />}
                    placeholder={dict.adminAuth.usernameOrEmailPlaceholder}
                    autoComplete="email"
                    autoFocus
                    className="!bg-[var(--surface-card)] !border-[var(--border-subtle)] hover:!border-[#235c52] dark:hover:!border-[#34d399] !text-[var(--foreground)] rounded-lg text-sm"
                    onChange={() => errorMessage && setErrorMessage(null)}
                  />
                </Form.Item>

                <Button
                  type="primary"
                  htmlType="submit"
                  block
                  loading={isSendingEmail}
                  className="!bg-[#235c52] hover:!bg-[#1b4941] dark:!bg-[#2a6f63] dark:hover:!bg-[#358376] !border-0 rounded-lg !h-11 sm:!h-10 font-medium text-sm flex items-center justify-center gap-2 transition-colors cursor-pointer text-white focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                >
                  <span>{dict.adminAuth.sendResetButton}</span>
                  <ArrowRightOutlined />
                </Button>
              </Form>
            )}

            {/* STEP 1: Enter OTP & New password */}
            {step === 1 && (
              <div className="space-y-5">
                <div className="flex items-center justify-between gap-3 p-3 rounded-lg bg-[var(--surface-muted)] border border-[var(--border-subtle)]">
                  <div className="flex items-center gap-2.5 overflow-hidden">
                    <div className="w-8 h-8 rounded-lg bg-[#eef5f3] dark:bg-[rgba(42,111,99,0.18)] flex items-center justify-center text-[#235c52] dark:text-[#34d399] shrink-0">
                      <MailOutlined />
                    </div>
                    <div className="truncate">
                      <div className="text-[11px] text-[var(--text-secondary)]">
                        {isVi ? "Mã đã gửi tới" : "Code sent to"}
                      </div>
                      <div className="text-xs font-semibold text-[var(--foreground)] truncate">
                        {email}
                      </div>
                    </div>
                  </div>
                  <Button
                    type="link"
                    size="small"
                    onClick={() => {
                      setErrorMessage(null);
                      setStep(0);
                    }}
                    icon={<EditOutlined />}
                    className="!text-xs !font-medium !text-[#235c52] dark:!text-[#34d399] !min-h-[36px] !px-1"
                  >
                    {isVi ? "Đổi email" : "Change"}
                  </Button>
                </div>

                <Form<ResetPasswordStepFormValues>
                  form={resetForm}
                  layout="vertical"
                  onFinish={onResetSubmit}
                  size="large"
                  requiredMark={false}
                >
                  <Form.Item
                    name="code"
                    label={
                      <div className="flex items-center justify-between w-full gap-2">
                        <span className="text-xs font-medium text-[var(--foreground)]">
                          {isVi ? "Mã xác thực (6 chữ số)" : "Verification code (6 digits)"}
                        </span>
                        <span className="text-[11px] text-[var(--text-secondary)] tabular-nums">
                          {isVi ? "Hiệu lực 10 phút" : "Expires in 10 min"}
                        </span>
                      </div>
                    }
                    rules={[
                      {
                        required: true,
                        message: isVi ? "Vui lòng nhập mã xác thực OTP" : "Please enter the OTP code",
                      },
                      {
                        pattern: /^\d{6}$/,
                        message: isVi
                          ? "Mã xác thực gồm đúng 6 chữ số"
                          : "Verification code must be 6 digits",
                      },
                    ]}
                  >
                    <div className="flex flex-col items-center gap-2">
                      <Input.OTP
                        length={6}
                        size="large"
                        autoFocus
                        className="w-full flex justify-between [&_input]:!rounded-lg [&_input]:!h-11 [&_input]:!text-base [&_input]:!font-semibold [&_input]:tabular-nums [&_input]:!bg-[var(--surface-card)] [&_input]:!border-[var(--border-subtle)] [&_input:hover]:!border-[#235c52] dark:[&_input:hover]:!border-[#34d399] [&_input:focus]:!border-[#235c52] dark:[&_input:focus]:!border-[#34d399] [&_input]:!text-[var(--foreground)]"
                        onChange={() => errorMessage && setErrorMessage(null)}
                      />
                    </div>
                  </Form.Item>

                  <div className="flex items-center justify-end -mt-2 mb-4">
                    {countdown > 0 ? (
                      <span className="text-xs text-[var(--text-secondary)] tabular-nums">
                        {isVi ? "Gửi lại mã sau" : "Resend code in"}{" "}
                        <span className="font-semibold text-[var(--foreground)]">{countdown}s</span>
                      </span>
                    ) : (
                      <Button
                        type="link"
                        size="small"
                        onClick={handleResendOtp}
                        loading={isSendingEmail}
                        icon={<ReloadOutlined />}
                        className="!text-xs !font-medium !text-[#235c52] dark:!text-[#34d399] !min-h-[36px] !px-1"
                      >
                        {isVi ? "Gửi lại mã OTP" : "Resend OTP"}
                      </Button>
                    )}
                  </div>

                  <Form.Item
                    name="newPassword"
                    label={
                      <span className="text-xs font-medium text-[var(--foreground)]">
                        {isVi ? "Mật khẩu mới" : "New password"}
                      </span>
                    }
                    rules={[
                      {
                        required: true,
                        message: isVi ? "Vui lòng nhập mật khẩu mới" : "Please enter a new password",
                      },
                      {
                        min: 8,
                        message: isVi
                          ? "Mật khẩu cần ít nhất 8 ký tự"
                          : "Password must be at least 8 characters",
                      },
                    ]}
                    hasFeedback
                  >
                    <Input.Password
                      prefix={<LockOutlined className="text-[var(--text-secondary)] mr-1.5" />}
                      autoComplete="new-password"
                      placeholder={isVi ? "Tối thiểu 8 ký tự" : "At least 8 characters"}
                      className="!bg-[var(--surface-card)] !border-[var(--border-subtle)] hover:!border-[#235c52] dark:hover:!border-[#34d399] !text-[var(--foreground)] rounded-lg text-sm"
                      onChange={(e) => setPasswordValue(e.target.value)}
                    />
                  </Form.Item>

                  {passwordValue && (
                    <div className="space-y-1.5 -mt-2 mb-4 px-0.5">
                      <div className="flex items-center justify-between text-[11px]">
                        <span className="text-[var(--text-secondary)]">
                          {isVi ? "Độ mạnh mật khẩu" : "Password strength"}
                        </span>
                        <span className="font-semibold" style={{ color: passwordStrength.color }}>
                          {passwordStrength.label}
                        </span>
                      </div>
                      <div className="grid grid-cols-4 gap-1.5 h-1.5">
                        {[1, 2, 3, 4].map((level) => (
                          <div
                            key={level}
                            className="rounded-full transition-colors duration-200"
                            style={{
                              backgroundColor:
                                level <= passwordStrength.score
                                  ? passwordStrength.color
                                  : isDark
                                    ? "#1e2836"
                                    : "#e6e9e7",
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
                      <span className="text-xs font-medium text-[var(--foreground)]">
                        {dict.adminAuth.confirmPasswordLabel}
                      </span>
                    }
                    rules={[
                      {
                        required: true,
                        message: isVi
                          ? "Vui lòng nhập lại mật khẩu"
                          : "Please confirm your new password",
                      },
                      ({ getFieldValue }) => ({
                        validator(_, value) {
                          if (!value || getFieldValue("newPassword") === value) {
                            return Promise.resolve();
                          }
                          return Promise.reject(
                            new Error(
                              isVi ? "Mật khẩu nhập lại không khớp" : "Passwords do not match",
                            ),
                          );
                        },
                      }),
                    ]}
                    hasFeedback
                  >
                    <Input.Password
                      prefix={
                        <SafetyCertificateOutlined className="text-[var(--text-secondary)] mr-1.5" />
                      }
                      autoComplete="new-password"
                      placeholder={isVi ? "Nhập lại mật khẩu mới" : "Re-enter new password"}
                      className="!bg-[var(--surface-card)] !border-[var(--border-subtle)] hover:!border-[#235c52] dark:hover:!border-[#34d399] !text-[var(--foreground)] rounded-lg text-sm"
                    />
                  </Form.Item>

                  <Button
                    type="primary"
                    htmlType="submit"
                    block
                    loading={isResettingPassword}
                    className="!bg-[#235c52] hover:!bg-[#1b4941] dark:!bg-[#2a6f63] dark:hover:!bg-[#358376] !border-0 rounded-lg !h-11 sm:!h-10 font-medium text-sm flex items-center justify-center gap-2 transition-colors cursor-pointer text-white !mt-2 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                  >
                    <span>{isVi ? "Xác nhận & Đổi mật khẩu" : "Confirm & Reset Password"}</span>
                    <KeyOutlined />
                  </Button>
                </Form>
              </div>
            )}

            {/* STEP 2: Done */}
            {step === 2 && (
              <div className="space-y-5 text-center py-2">
                <div className="w-12 h-12 mx-auto rounded-full bg-[#eef5f3] dark:bg-[rgba(42,111,99,0.2)] border border-[#235c52]/25 dark:border-[#34d399]/25 flex items-center justify-center text-[#235c52] dark:text-[#34d399]">
                  <CheckCircleFilled className="text-xl" />
                </div>
                <div className="space-y-1.5">
                  <p className="text-sm font-medium text-[var(--foreground)]">
                    {isVi ? "Mật khẩu tài khoản " : "Password for "}
                    <span className="text-[#235c52] dark:text-[#34d399] font-semibold">
                      {email}
                    </span>
                    {isVi ? " đã được cập nhật." : " has been updated."}
                  </p>
                  <p className="text-xs text-[var(--text-secondary)] tabular-nums">
                    {isVi
                      ? `Tự động chuyển về trang đăng nhập sau ${redirectCount}s...`
                      : `Redirecting to sign in in ${redirectCount}s...`}
                  </p>
                </div>
                <Link
                  href="/admin/login"
                  className="flex h-11 sm:h-10 items-center justify-center gap-2 rounded-lg !bg-[#235c52] hover:!bg-[#1b4941] dark:!bg-[#2a6f63] dark:hover:!bg-[#358376] text-sm font-medium !text-white transition-colors no-underline hover:!text-white focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                >
                  <span>{dict.adminAuth.loginButton}</span>
                  <ArrowRightOutlined />
                </Link>
              </div>
            )}

            {/* Footer Navigation */}
            <div className="pt-4 mt-5 border-t border-[var(--border-subtle)] flex items-center justify-between gap-2 text-xs text-[var(--text-secondary)]">
              <span className="flex items-center gap-1.5">
                <SafetyCertificateOutlined className="text-[#235c52] dark:text-[#34d399]" />
                <span>{isVi ? "Kết nối bảo mật" : "Secure connection"}</span>
              </span>
              <Link
                href="/admin/login"
                className="inline-flex items-center gap-1.5 min-h-[44px] sm:min-h-[36px] px-1 rounded-md font-medium text-[var(--text-secondary)] hover:text-[#235c52] dark:hover:text-[#34d399] transition-colors no-underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
              >
                <ArrowLeftOutlined className="text-[11px]" />
                <span>{dict.adminAuth.backToLogin}</span>
              </Link>
            </div>
          </main>
        </div>
      </div>
    </ConfigProvider>
  );
}
