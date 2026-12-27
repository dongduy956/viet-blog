"use client";

import { useEffect, useState } from "react";
import { getApiErrorMessage } from "@/libs/api";
import { useRegister } from "@/services/authService";
import {
  ArrowLeftOutlined,
  ArrowRightOutlined,
  LockOutlined,
  MailOutlined,
  MoonOutlined,
  SafetyCertificateOutlined,
  SunOutlined,
  UploadOutlined,
  UserOutlined,
} from "@ant-design/icons";
import { App, Avatar, Button, ConfigProvider, Form, Input, Tooltip, Upload, theme } from "antd";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useLanguage } from "@/contexts/LanguageContext";
import { useTheme } from "@/contexts/ThemeContext";
import type { RegisterFormValues } from "../types";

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

export default function RegisterPage() {
  const router = useRouter();
  const { message } = App.useApp();
  const { isDark, toggleTheme } = useTheme();
  const { locale, dict, toggleLocale } = useLanguage();
  const isVi = locale === "vi";

  const { register, isMutating } = useRegister();
  const [form] = Form.useForm<RegisterFormValues>();
  const [avatarFile, setAvatarFile] = useState<File | null>(null);
  const [avatarPreview, setAvatarPreview] = useState<string | null>(null);

  useEffect(() => {
    return () => {
      if (avatarPreview) URL.revokeObjectURL(avatarPreview);
    };
  }, [avatarPreview]);

  const onFinish = async (values: RegisterFormValues) => {
    try {
      let avatarPayload = {};
      if (avatarFile) {
        const avatarFileContent = await new Promise<string>((resolve, reject) => {
          const reader = new FileReader();
          reader.onload = () =>
            typeof reader.result === "string"
              ? resolve(reader.result)
              : reject(new Error(isVi ? "Không thể đọc ảnh đại diện" : "Unable to read avatar file"));
          reader.onerror = () =>
            reject(
              reader.error ??
                new Error(isVi ? "Không thể đọc ảnh đại diện" : "Unable to read avatar file"),
            );
          reader.readAsDataURL(avatarFile);
        });
        avatarPayload = {
          avatarFileContent,
          avatarFileName: avatarFile.name,
          avatarMimeType: avatarFile.type,
        };
      }
      const result = await register({
        email: values.email,
        username: values.username,
        displayName: values.displayName,
        password: values.password,
        ...avatarPayload,
      });
      const avatarWarning = avatarFile && !result.avatarUploaded ? "&avatarFailed=1" : "";
      router.replace(
        `/admin/login?registered=1&username=${encodeURIComponent(result.username)}${avatarWarning}`,
      );
    } catch (error) {
      message.error(
        getApiErrorMessage(
          error,
          isVi
            ? "Không thể tạo tài khoản. Email hoặc tên đăng nhập có thể đã được sử dụng."
            : "Unable to create account. Email or username may already be in use.",
        ),
      );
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

          {/* Editorial Register Card */}
          <main className="admin-auth bg-[var(--surface-card)] border border-[var(--border-subtle)] rounded-2xl p-5 sm:p-8 shadow-sm">
            <div className="text-center mb-6">
              <div className="w-11 h-11 mx-auto mb-3 rounded-xl bg-[#eef5f3] dark:bg-[rgba(42,111,99,0.18)] flex items-center justify-center">
                <VietBlogLeafMark className="w-6 h-6" />
              </div>
              <h1 className="text-2xl font-bold tracking-tight text-[var(--foreground)] mb-1">
                {dict.adminAuth.registerTitle}
              </h1>
              <p className="text-[13px] text-[var(--text-secondary)] leading-relaxed">
                {dict.adminAuth.registerSubtitle}
              </p>
            </div>

            <Form<RegisterFormValues>
              form={form}
              name="admin_register"
              layout="vertical"
              onFinish={onFinish}
              size="large"
              requiredMark={false}
            >
              {/* Optional Avatar Upload */}
              <div className="flex items-center gap-4 p-3.5 mb-5 rounded-lg border border-[var(--border-subtle)] bg-[var(--surface-muted)]">
                <Avatar
                  src={avatarPreview || undefined}
                  icon={<UserOutlined />}
                  size={52}
                  className="bg-[#eef5f3] dark:bg-[rgba(42,111,99,0.22)] text-[#235c52] dark:text-[#34d399] flex-shrink-0"
                />
                <div className="min-w-0">
                  <div className="text-xs font-medium text-[var(--foreground)]">
                    {isVi ? "Ảnh đại diện (không bắt buộc)" : "Avatar (optional)"}
                  </div>
                  <div className="text-[11px] text-[var(--text-secondary)] mb-2 tabular-nums">
                    {isVi ? "JPG, PNG, WebP · tối đa 2 MB" : "JPG, PNG, WebP · max 2 MB"}
                  </div>
                  <Upload
                    accept="image/jpeg,image/png,image/webp"
                    showUploadList={false}
                    beforeUpload={(file) => {
                      if (
                        !["image/jpeg", "image/png", "image/webp"].includes(file.type) ||
                        file.size === 0 ||
                        file.size > 2 * 1024 * 1024
                      ) {
                        message.error(
                          isVi
                            ? "Vui lòng chọn ảnh JPG, PNG hoặc WebP không quá 2 MB."
                            : "Please choose a JPG, PNG, or WebP image up to 2 MB.",
                        );
                        return Upload.LIST_IGNORE;
                      }
                      setAvatarFile(file);
                      setAvatarPreview(URL.createObjectURL(file));
                      return false;
                    }}
                  >
                    <Button
                      size="small"
                      icon={<UploadOutlined />}
                      className="!rounded-lg !min-h-[36px]"
                    >
                      {avatarFile
                        ? isVi
                          ? "Thay đổi ảnh"
                          : "Change image"
                        : isVi
                          ? "Chọn ảnh"
                          : "Choose image"}
                    </Button>
                  </Upload>
                  {avatarFile && (
                    <div className="mt-1.5 truncate text-[11px] text-[#235c52] dark:text-[#34d399]">
                      {avatarFile.name}
                    </div>
                  )}
                </div>
              </div>

              <Form.Item
                name="displayName"
                label={
                  <span className="text-xs font-medium text-[var(--foreground)]">
                    {dict.adminUsers.fullNameLabel}
                  </span>
                }
                rules={[
                  {
                    required: true,
                    whitespace: true,
                    message: isVi ? "Vui lòng nhập họ và tên" : "Please enter your full name",
                  },
                  {
                    max: 150,
                    message: isVi
                      ? "Họ và tên tối đa 150 ký tự"
                      : "Full name must be at most 150 characters",
                  },
                ]}
              >
                <Input
                  prefix={<UserOutlined className="text-[var(--text-secondary)] mr-1.5" />}
                  placeholder={dict.adminUsers.fullNamePlaceholder}
                  maxLength={150}
                  className="rounded-lg text-sm !bg-[var(--surface-card)] !border-[var(--border-subtle)] hover:!border-[#235c52] dark:hover:!border-[#34d399] !text-[var(--foreground)]"
                />
              </Form.Item>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-x-4">
                <Form.Item
                  name="username"
                  label={
                    <span className="text-xs font-medium text-[var(--foreground)]">
                      {dict.adminUsers.usernameLabel}
                    </span>
                  }
                  rules={[
                    {
                      required: true,
                      whitespace: true,
                      message: dict.adminUsers.usernameRequired,
                    },
                    {
                      min: 3,
                      message: isVi ? "Tối thiểu 3 ký tự" : "Minimum 3 characters",
                    },
                    {
                      max: 30,
                      message: isVi ? "Tối đa 30 ký tự" : "Maximum 30 characters",
                    },
                    {
                      pattern: /^[a-zA-Z0-9._-]+$/,
                      message: isVi
                        ? "Chỉ dùng chữ, số, dấu chấm và gạch nối"
                        : "Use letters, numbers, dots, underscores, or hyphens only",
                    },
                  ]}
                >
                  <Input
                    prefix={<UserOutlined className="text-[var(--text-secondary)] mr-1.5" />}
                    placeholder={dict.adminUsers.usernamePlaceholder}
                    maxLength={30}
                    autoComplete="username"
                    className="rounded-lg text-sm !bg-[var(--surface-card)] !border-[var(--border-subtle)] hover:!border-[#235c52] dark:hover:!border-[#34d399] !text-[var(--foreground)]"
                  />
                </Form.Item>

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
                      whitespace: true,
                      message: dict.adminUsers.emailRequired,
                    },
                    {
                      type: "email",
                      message: dict.adminUsers.emailInvalid,
                    },
                  ]}
                >
                  <Input
                    prefix={<MailOutlined className="text-[var(--text-secondary)] mr-1.5" />}
                    placeholder={dict.adminUsers.emailPlaceholder}
                    autoComplete="email"
                    className="rounded-lg text-sm !bg-[var(--surface-card)] !border-[var(--border-subtle)] hover:!border-[#235c52] dark:hover:!border-[#34d399] !text-[var(--foreground)]"
                  />
                </Form.Item>
              </div>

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
                    message: isVi ? "Vui lòng nhập mật khẩu" : "Please enter a password",
                  },
                  {
                    min: 8,
                    message: isVi
                      ? "Mật khẩu phải có ít nhất 8 ký tự"
                      : "Password must be at least 8 characters",
                  },
                ]}
                hasFeedback
              >
                <Input.Password
                  prefix={<LockOutlined className="text-[var(--text-secondary)] mr-1.5" />}
                  placeholder={isVi ? "Tối thiểu 8 ký tự" : "At least 8 characters"}
                  autoComplete="new-password"
                  className="rounded-lg text-sm !bg-[var(--surface-card)] !border-[var(--border-subtle)] hover:!border-[#235c52] dark:hover:!border-[#34d399] !text-[var(--foreground)]"
                />
              </Form.Item>

              <Form.Item
                name="confirmPassword"
                label={
                  <span className="text-xs font-medium text-[var(--foreground)]">
                    {dict.adminAuth.confirmPasswordLabel}
                  </span>
                }
                dependencies={["password"]}
                hasFeedback
                rules={[
                  {
                    required: true,
                    message: isVi
                      ? "Vui lòng xác nhận mật khẩu"
                      : "Please confirm your password",
                  },
                  ({ getFieldValue }) => ({
                    validator(_, value) {
                      return !value || getFieldValue("password") === value
                        ? Promise.resolve()
                        : Promise.reject(
                            new Error(
                              isVi
                                ? "Mật khẩu xác nhận không khớp"
                                : "Passwords do not match",
                            ),
                          );
                    },
                  }),
                ]}
              >
                <Input.Password
                  prefix={<LockOutlined className="text-[var(--text-secondary)] mr-1.5" />}
                  placeholder={isVi ? "Nhập lại mật khẩu" : "Re-enter password"}
                  autoComplete="new-password"
                  className="rounded-lg text-sm !bg-[var(--surface-card)] !border-[var(--border-subtle)] hover:!border-[#235c52] dark:hover:!border-[#34d399] !text-[var(--foreground)]"
                />
              </Form.Item>

              <Form.Item className="!mb-4">
                <Button
                  type="primary"
                  htmlType="submit"
                  block
                  loading={isMutating}
                  className="!bg-[#235c52] hover:!bg-[#1b4941] dark:!bg-[#2a6f63] dark:hover:!bg-[#358376] !border-0 rounded-lg !h-11 sm:!h-10 font-medium text-sm flex items-center justify-center gap-2 transition-colors cursor-pointer text-white focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                >
                  <span>{dict.adminAuth.registerButton}</span>
                  <ArrowRightOutlined />
                </Button>
              </Form.Item>

              <div className="text-center text-[13px] text-[var(--text-secondary)]">
                {dict.adminAuth.alreadyHaveAccount}{" "}
                <Link
                  href="/admin/login"
                  className="inline-flex items-center min-h-[44px] sm:min-h-[36px] px-1 rounded-md text-[#235c52] dark:text-[#34d399] hover:underline font-semibold no-underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                >
                  {dict.adminAuth.loginButton}
                </Link>
              </div>
            </Form>

            <div className="pt-4 mt-4 border-t border-[var(--border-subtle)] flex items-center justify-between gap-2 text-xs text-[var(--text-secondary)]">
              <span className="flex items-center gap-1.5">
                <SafetyCertificateOutlined className="text-[#235c52] dark:text-[#34d399]" />
                <span>{isVi ? "Kết nối bảo mật" : "Secure connection"}</span>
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
