"use client";

import { useEffect, useMemo } from "react";
import { Alert, App, Button, Form, Input, Skeleton, Switch } from "antd";
import { SaveOutlined } from "@ant-design/icons";
import {
  AdminPageHeader,
  AdminWorkspaceTabs,
  type WorkspaceTabItem,
} from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import { getApiErrorMessage } from "@/libs/api";
import { useSettings, useUpdateSettings } from "@/services/settingsService";
import { ACTION_BITS, hasPermission } from "../../_layout/permissions";
import { useCurrentAdminAccess } from "../../_layout/useAdminAccess";

interface GeneralSettingsForm {
  siteName: string;
  tagline: string;
  description: string;
  contactEmail: string;
  registrationEnabled: boolean;
  defaultTitle: string;
  defaultDescription: string;
}

const defaults: GeneralSettingsForm = {
  siteName: "App",
  tagline: "Những câu chuyện đẹp cho một cuộc sống ý nghĩa",
  description:
    "Nền tảng blog chia sẻ tri thức, phong cách sống, sức khỏe và công nghệ.",
  contactEmail: "support@app.local",
  registrationEnabled: true,
  defaultTitle: "App",
  defaultDescription: "Khám phá bài viết mới từ cộng đồng App.",
};

export default function GeneralSettingsPage() {
  const { message } = App.useApp();
  const { locale, dict } = useLanguage();
  const isVi = locale === "vi";
  const access = useCurrentAdminAccess();
  const canUpdate = hasPermission(access, "settings", ACTION_BITS.update);

  const query = useSettings();
  const { trigger: updateSettings, isMutating } = useUpdateSettings();
  const [form] = Form.useForm<GeneralSettingsForm>();

  const settingsTabs = useMemo<WorkspaceTabItem[]>(
    () => [
      {
        key: "general",
        href: "/admin/settings/general",
        label: dict.admin.generalSettings,
        module: "settings",
        actionBit: ACTION_BITS.read,
      },
      {
        key: "profile",
        href: "/admin/settings/profile",
        label: dict.admin.profile,
      },
    ],
    [dict],
  );

  const settingsByKey = useMemo(
    () =>
      new Map(
        (query.data?.settings ?? []).map((setting) => [setting.key, setting]),
      ),
    [query.data?.settings],
  );

  const initialValues = useMemo<GeneralSettingsForm>(() => {
    const value = (key: string, fallback: string) =>
      settingsByKey.get(key)?.value ?? fallback;

    return {
      siteName: value("site.name", defaults.siteName),
      tagline: value("site.tagline", defaults.tagline),
      description: value("site.description", defaults.description),
      contactEmail: value("site.contact_email", defaults.contactEmail),
      registrationEnabled:
        value("content.registration_enabled", "true") === "true",
      defaultTitle: value("seo.default_title", defaults.defaultTitle),
      defaultDescription: value(
        "seo.default_description",
        defaults.defaultDescription,
      ),
    };
  }, [settingsByKey]);

  useEffect(() => {
    if (!query.data) return;
    form.setFieldsValue(initialValues);
  }, [query.data, form, initialValues]);

  const handleReset = () => {
    form.setFieldsValue(initialValues);
  };

  const handleSave = async (values: GeneralSettingsForm) => {
    if (!canUpdate) return;
    const siteName = values.siteName?.trim() ?? "";
    const contactEmail = values.contactEmail?.trim() ?? "";

    if (!siteName || !contactEmail.includes("@")) {
      message.warning(
        isVi
          ? "Tên website và email liên hệ phải hợp lệ."
          : "Enter a valid site name and contact email.",
      );
      return;
    }

    try {
      await updateSettings({
        settings: [
          {
            key: "site.name",
            value: siteName,
            valueType: "string",
            description: "Tên hiển thị của website",
            isPublic: true,
          },
          {
            key: "site.tagline",
            value: (values.tagline ?? "").trim(),
            valueType: "string",
            description: "Thông điệp ngắn của website",
            isPublic: true,
          },
          {
            key: "site.description",
            value: (values.description ?? "").trim(),
            valueType: "string",
            description: "Mô tả mặc định của website",
            isPublic: true,
          },
          {
            key: "site.contact_email",
            value: contactEmail,
            valueType: "string",
            description: "Email hỗ trợ chính",
            isPublic: true,
          },
          {
            key: "content.registration_enabled",
            value: String(Boolean(values.registrationEnabled)),
            valueType: "boolean",
            description: "Cho phép đăng ký tài khoản mới",
            isPublic: false,
          },
          {
            key: "seo.default_title",
            value: (values.defaultTitle ?? "").trim(),
            valueType: "string",
            description: "Tiêu đề SEO mặc định",
            isPublic: true,
          },
          {
            key: "seo.default_description",
            value: (values.defaultDescription ?? "").trim(),
            valueType: "string",
            description: "Mô tả SEO mặc định",
            isPublic: true,
          },
        ],
      });
      await query.mutate();
      message.success(dict.adminSettings.saveSuccess);
    } catch (error) {
      message.error(getApiErrorMessage(error, dict.common.errorOccurred));
    }
  };

  return (
    <div className="w-full min-w-0 max-w-5xl space-y-5">
      <AdminWorkspaceTabs
        tabs={settingsTabs}
        activeKey="general"
        access={access}
      />

      <AdminPageHeader
        title={dict.adminSettings.generalTitle}
        subtitle={dict.adminSettings.generalSubtitle}
      />

      {!canUpdate && (
        <Alert type="info" showIcon title={dict.admin.readOnlyNotice} />
      )}

      {query.error && (
        <Alert
          type="error"
          showIcon
          title={dict.common.cannotLoadData}
          action={
            <Button size="small" onClick={() => void query.mutate()}>
              {dict.common.retry}
            </Button>
          }
        />
      )}

      {query.isLoading ? (
        <Skeleton active paragraph={{ rows: 10 }} />
      ) : (
        <Form<GeneralSettingsForm>
          form={form}
          layout="vertical"
          initialValues={initialValues}
          onFinish={(values) => void handleSave(values)}
          disabled={!canUpdate}
          requiredMark={false}
          className="space-y-6"
        >
          {/* Section 1: Site Identity */}
          <section className="grid grid-cols-1 lg:grid-cols-[260px_minmax(0,1fr)] gap-4 lg:gap-6 items-start">
            <div className="space-y-1">
              <h2 className="m-0 text-[15px] font-semibold text-[var(--foreground)]">
                {dict.adminSettings.siteIdentityTitle}
              </h2>
              <p className="m-0 text-xs text-[var(--text-secondary)] leading-relaxed">
                {dict.adminSettings.siteIdentityDesc}
              </p>
            </div>

            <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-card)] p-5 sm:p-6">
              <div className="grid grid-cols-1 md:grid-cols-2 gap-x-4">
                <Form.Item
                  name="siteName"
                  label={dict.adminSettings.siteNameLabel}
                  rules={[
                    {
                      required: true,
                      whitespace: true,
                      message: isVi
                        ? "Vui lòng nhập tên website."
                        : "Please enter site name.",
                    },
                  ]}
                >
                  <Input maxLength={150} />
                </Form.Item>

                <Form.Item
                  name="contactEmail"
                  label={dict.adminSettings.contactEmailLabel}
                  rules={[
                    {
                      required: true,
                      message: dict.adminUsers.emailRequired,
                    },
                    {
                      type: "email",
                      message: dict.adminUsers.emailInvalid,
                    },
                  ]}
                >
                  <Input type="email" maxLength={320} />
                </Form.Item>
              </div>

              <Form.Item
                name="tagline"
                label={dict.adminSettings.siteTaglineLabel}
              >
                <Input maxLength={300} />
              </Form.Item>

              <Form.Item
                name="description"
                label={isVi ? "Mô tả website" : "Website description"}
                className="!mb-0"
              >
                <Input.TextArea rows={3} maxLength={1000} showCount />
              </Form.Item>
            </div>
          </section>

          {/* Section 2: Content & Registration */}
          <section className="grid grid-cols-1 lg:grid-cols-[260px_minmax(0,1fr)] gap-4 lg:gap-6 items-start pt-5 border-t border-[var(--border-subtle)]">
            <div className="space-y-1">
              <h2 className="m-0 text-[15px] font-semibold text-[var(--foreground)]">
                {isVi ? "Tính năng thành viên" : "Member registration"}
              </h2>
              <p className="m-0 text-xs text-[var(--text-secondary)] leading-relaxed">
                {isVi
                  ? "Kiểm soát việc cho phép độc giả tự tạo tài khoản mới."
                  : "Control whether new readers can register accounts."}
              </p>
            </div>

            <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-card)] p-5 sm:p-6">
              <div className="flex items-center justify-between gap-4">
                <div className="min-w-0">
                  <div className="text-[13px] font-semibold text-[var(--foreground)]">
                    {isVi ? "Cho phép đăng ký" : "Allow registration"}
                  </div>
                  <p className="m-0 mt-0.5 text-xs text-[var(--text-secondary)]">
                    {isVi
                      ? "Mở biểu mẫu tạo tài khoản cho người dùng mới."
                      : "Allow new users to open the registration form."}
                  </p>
                </div>
                <Form.Item
                  name="registrationEnabled"
                  valuePropName="checked"
                  noStyle
                >
                  <Switch disabled={!canUpdate} />
                </Form.Item>
              </div>
            </div>
          </section>

          {/* Section 3: Search Engine Defaults */}
          <section className="grid grid-cols-1 lg:grid-cols-[260px_minmax(0,1fr)] gap-4 lg:gap-6 items-start pt-5 border-t border-[var(--border-subtle)]">
            <div className="space-y-1">
              <h2 className="m-0 text-[15px] font-semibold text-[var(--foreground)]">
                {isVi ? "Hiển thị tìm kiếm (SEO)" : "Search engine defaults"}
              </h2>
              <p className="m-0 text-xs text-[var(--text-secondary)] leading-relaxed">
                {isVi
                  ? "Tiêu đề và mô tả mặc định khi chia sẻ hoặc lập chỉ mục."
                  : "Default title and description metadata for search engines."}
              </p>
            </div>

            <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-card)] p-5 sm:p-6 space-y-4">
              <Form.Item
                name="defaultTitle"
                label={isVi ? "Tiêu đề mặc định" : "Default title"}
              >
                <Input maxLength={200} />
              </Form.Item>

              <Form.Item
                name="defaultDescription"
                label={isVi ? "Mô tả mặc định" : "Default description"}
                className="!mb-0"
              >
                <Input.TextArea rows={3} maxLength={500} showCount />
              </Form.Item>

              <div className="flex flex-wrap items-center gap-2.5 pt-4 border-t border-[var(--border-subtle)]">
                <Button
                  type="primary"
                  htmlType="submit"
                  icon={<SaveOutlined className="text-xs" />}
                  loading={isMutating}
                  disabled={!canUpdate || !!query.error}
                  className="!min-h-[44px] sm:!min-h-[36px] sm:!h-9 !rounded-lg !border-0 !bg-[#235c52] hover:!bg-[#1b4941] dark:!bg-[#2a6f63] dark:hover:!bg-[#358376] text-xs font-semibold text-white"
                >
                  {dict.adminSettings.saveSettings}
                </Button>
                <Button
                  htmlType="button"
                  onClick={handleReset}
                  disabled={isMutating || !canUpdate}
                  className="!min-h-[44px] sm:!min-h-[36px] sm:!h-9 !rounded-lg !border-[var(--border-subtle)] !bg-[var(--surface-card)] !text-[var(--foreground)] text-xs font-medium"
                >
                  {dict.common.cancel}
                </Button>
              </div>
            </div>
          </section>
        </Form>
      )}
    </div>
  );
}
