"use client";

import { useEffect, useMemo, useState } from "react";
import { Alert, App, Avatar, Button, Form, Input, Skeleton, Upload } from "antd";
import Link from "next/link";
import { SafetyCertificateOutlined, SaveOutlined, UploadOutlined, UserOutlined } from "@ant-design/icons";
import {
  AdminPageHeader,
  AdminWorkspaceTabs,
  type WorkspaceTabItem,
} from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import { cdnThumbnail } from "@/libs/cdnImage";
import { getApiErrorMessage, type UpdateCurrentUserRequest } from "@/libs/api";
import { useCurrentUser, useUpdateCurrentUser } from "@/services/userService";
import { ACTION_BITS } from "../../_layout/permissions";
import { useCurrentAdminAccess } from "../../_layout/useAdminAccess";

const MAX_AVATAR_SIZE = 2 * 1024 * 1024;
const AVATAR_TYPES = ["image/jpeg", "image/png", "image/webp"];

function readAsBase64(
  file: File,
  unreadableMessage = "Không thể đọc ảnh đại diện",
) {
  return new Promise<string>((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => {
      const result = typeof reader.result === "string" ? reader.result : "";
      const base64 = result.split(",", 2)[1];
      if (base64) resolve(base64);
      else reject(new Error(unreadableMessage));
    };
    reader.onerror = () => reject(reader.error ?? new Error(unreadableMessage));
    reader.readAsDataURL(file);
  });
}

export default function AdminProfilePage() {
  const { locale, dict } = useLanguage();
  const isVi = locale === "vi";
  const { message } = App.useApp();
  const access = useCurrentAdminAccess();

  const query = useCurrentUser();
  const { trigger, isMutating } = useUpdateCurrentUser();
  const [form] = Form.useForm<UpdateCurrentUserRequest>();
  const [avatarFile, setAvatarFile] = useState<File | null>(null);
  const [avatarPreview, setAvatarPreview] = useState<string | null>(null);
  const [avatarInputKey, setAvatarInputKey] = useState(0);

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

  useEffect(() => {
    if (!query.data) return;
    form.setFieldsValue({
      email: query.data.email,
      username: query.data.username,
      displayName: query.data.displayName,
      bio: query.data.bio ?? "",
    });
  }, [query.data, form]);

  const reset = () => {
    if (!query.data) return;
    form.setFieldsValue({
      email: query.data.email,
      username: query.data.username,
      displayName: query.data.displayName,
      bio: query.data.bio ?? "",
    });
    setAvatarFile(null);
    setAvatarPreview(query.data.avatarUrl || null);
    setAvatarInputKey((key) => key + 1);
  };

  const save = async (values: UpdateCurrentUserRequest) => {
    try {
      const payload = { ...values };
      if (avatarFile) {
        payload.avatarFileContent = await readAsBase64(
          avatarFile,
          isVi ? "Không thể đọc ảnh đại diện" : "Unable to read avatar image",
        );
        payload.avatarFileName = avatarFile.name;
        payload.avatarMimeType = avatarFile.type;
      }

      await trigger(payload);
      setAvatarFile(null);
      setAvatarInputKey((key) => key + 1);
      await query.mutate();
      message.success(dict.adminSettings.profileSaved);
    } catch (error) {
      message.error(
        getApiErrorMessage(
          error,
          isVi ? "Không thể lưu hồ sơ" : "Unable to save profile",
        ),
      );
    }
  };

  return (
    <div className="w-full min-w-0 max-w-5xl space-y-5">
      <AdminWorkspaceTabs
        tabs={settingsTabs}
        activeKey="profile"
        access={access}
      />

      <AdminPageHeader
        title={dict.adminSettings.profileTitle}
        subtitle={dict.adminSettings.profileSubtitle}
      />

      {query.isLoading ? (
        <Skeleton active paragraph={{ rows: 8 }} />
      ) : query.error ? (
        <Alert
          type="error"
          showIcon
          title={
            isVi ? "Không thể tải hồ sơ" : "Unable to load profile"
          }
          action={
            <Button size="small" onClick={() => void query.mutate()}>
              {dict.common.retry}
            </Button>
          }
        />
      ) : (
        <section className="grid grid-cols-1 lg:grid-cols-[260px_minmax(0,1fr)] gap-4 lg:gap-6 items-start">
          <div className="space-y-1">
            <h2 className="m-0 text-[15px] font-semibold text-[var(--foreground)]">
              {dict.adminSettings.accountInfoTitle}
            </h2>
            <p className="m-0 text-xs text-[var(--text-secondary)] leading-relaxed">
              {dict.adminSettings.accountInfoDesc}
            </p>
            <Link href="/ca-nhan/bao-mat" className="inline-flex min-h-11 items-center gap-2 text-sm font-semibold">
              <SafetyCertificateOutlined aria-hidden />
              {isVi ? "Mật khẩu và bảo mật" : "Password and security"}
            </Link>
          </div>

          <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-card)] p-5 sm:p-6">
            <div className="flex flex-wrap items-center gap-4 p-4 rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-muted)] mb-5">
              <Avatar
                src={cdnThumbnail(avatarPreview || query.data?.avatarUrl)}
                icon={<UserOutlined />}
                size={64}
                className="bg-[var(--primary-light)] text-[#235c52] dark:text-[#34d399] border border-[var(--border-subtle)] shrink-0"
              />
              <div className="min-w-0">
                <Upload
                  key={avatarInputKey}
                  accept={AVATAR_TYPES.join(",")}
                  showUploadList={false}
                  beforeUpload={(file) => {
                    if (!AVATAR_TYPES.includes(file.type)) {
                      message.error(
                        isVi
                          ? "Vui lòng chọn ảnh JPG, PNG hoặc WebP"
                          : "Choose a JPG, PNG, or WebP image",
                      );
                      return Upload.LIST_IGNORE;
                    }
                    if (file.size > MAX_AVATAR_SIZE) {
                      message.error(
                        isVi
                          ? "Ảnh đại diện không được vượt quá 2 MB"
                          : "Avatar must not exceed 2 MB",
                      );
                      return Upload.LIST_IGNORE;
                    }

                    setAvatarFile(file);
                    const reader = new FileReader();
                    reader.onload = () =>
                      setAvatarPreview(
                        typeof reader.result === "string"
                          ? reader.result
                          : null,
                      );
                    reader.readAsDataURL(file);
                    return false;
                  }}
                >
                  <Button
                    icon={<UploadOutlined className="text-xs" />}
                    className="!min-h-[36px] !rounded-lg !border-[var(--border-subtle)] !bg-[var(--surface-card)] text-xs font-medium"
                  >
                    {dict.adminSettings.changeAvatar}
                  </Button>
                </Upload>
                <div className="mt-1.5 text-xs text-[var(--text-secondary)]">
                  {avatarFile?.name ??
                    (isVi
                      ? "JPG, PNG hoặc WebP tối đa 2 MB"
                      : "JPG, PNG, or WebP up to 2 MB")}
                </div>
              </div>
            </div>

            <Form
              form={form}
              layout="vertical"
              onFinish={(values) => void save(values)}
              requiredMark={false}
            >
              <Form.Item
                name="displayName"
                label={dict.adminSettings.fullNameLabel}
                rules={[
                  {
                    required: true,
                    whitespace: true,
                    message: isVi
                      ? "Vui lòng nhập họ và tên."
                      : "Please enter full name.",
                  },
                ]}
              >
                <Input maxLength={150} />
              </Form.Item>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-x-4">
                <Form.Item
                  name="username"
                  label={dict.adminUsers.usernameLabel}
                  rules={[
                    {
                      required: true,
                      whitespace: true,
                      message: dict.adminUsers.usernameRequired,
                    },
                  ]}
                >
                  <Input className="font-mono text-xs" />
                </Form.Item>

                <Form.Item
                  name="email"
                  label={dict.adminSettings.emailLabel}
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
                  <Input type="email" />
                </Form.Item>
              </div>

              <Form.Item
                name="bio"
                label={dict.adminSettings.bioLabel}
                className="!mb-0"
              >
                <Input.TextArea
                  rows={4}
                  maxLength={1000}
                  placeholder={
                    isVi
                      ? "Giới thiệu đôi nét về bản thân..."
                      : "Tell something about yourself..."
                  }
                />
              </Form.Item>

              <div className="flex flex-wrap items-center gap-2.5 pt-4 mt-5 border-t border-[var(--border-subtle)]">
                <Button
                  type="primary"
                  htmlType="submit"
                  icon={<SaveOutlined className="text-xs" />}
                  loading={isMutating}
                  className="!min-h-[44px] sm:!min-h-[36px] sm:!h-9 !rounded-lg !border-0 !bg-[#235c52] hover:!bg-[#1b4941] dark:!bg-[#2a6f63] dark:hover:!bg-[#358376] text-xs font-semibold text-white"
                >
                  {dict.adminSettings.saveProfile}
                </Button>
                <Button
                  htmlType="button"
                  onClick={reset}
                  disabled={isMutating}
                  className="!min-h-[44px] sm:!min-h-[36px] sm:!h-9 !rounded-lg !border-[var(--border-subtle)] !bg-[var(--surface-card)] !text-[var(--foreground)] text-xs font-medium"
                >
                  {dict.common.cancel}
                </Button>
              </div>
            </Form>
          </div>
        </section>
      )}
    </div>
  );
}
