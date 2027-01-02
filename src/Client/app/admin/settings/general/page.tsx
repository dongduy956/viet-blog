"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useSWRConfig } from "swr";
import { Alert, App, Button, Form, Input, InputNumber, Skeleton, type FormRule } from "antd";
import {
  FacebookFilled, InstagramOutlined, LinkedinFilled, SaveOutlined, TikTokOutlined, UndoOutlined, YoutubeFilled,
} from "@ant-design/icons";
import {
  AdminPageHeader,
  AdminWorkspaceTabs,
  type WorkspaceTabItem,
} from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import { getApiErrorMessage } from "@/libs/api";
import { changedSettings, isHttpUrl, settingsToForm, type SettingsFormValues } from "@/libs/settingsForm";
import { refreshPublicSettings } from "@/services/siteSettings.actions";
import { PUBLIC_SETTINGS_PATH, resolveSiteSettings, type SettingItem } from "@/services/siteSettings";
import { useSettings, useUpdateSettings } from "@/services/settingsService";
import { ACTION_BITS, hasPermission } from "../../_layout/permissions";
import { useCurrentAdminAccess } from "../../_layout/useAdminAccess";
import { ImageField } from "./ImageField";
import { SettingsSection, SwitchField } from "./SettingsSection";

const NO_SETTINGS: SettingItem[] = [];

const SOCIAL_FIELDS = [
  { name: "social.facebook_url", label: "Facebook", icon: <FacebookFilled />, placeholder: "https://facebook.com/…" },
  { name: "social.instagram_url", label: "Instagram", icon: <InstagramOutlined />, placeholder: "https://instagram.com/…" },
  { name: "social.youtube_url", label: "YouTube", icon: <YoutubeFilled />, placeholder: "https://youtube.com/@…" },
  { name: "social.tiktok_url", label: "TikTok", icon: <TikTokOutlined />, placeholder: "https://tiktok.com/@…" },
  { name: "social.linkedin_url", label: "LinkedIn", icon: <LinkedinFilled />, placeholder: "https://linkedin.com/company/…" },
];

export default function GeneralSettingsPage() {
  const router = useRouter();
  const { message, modal } = App.useApp();
  const { mutate } = useSWRConfig();
  const { locale, dict } = useLanguage();
  const t = (vi: string, en: string) => locale === "vi" ? vi : en;
  const labels = dict.adminSettings;
  const access = useCurrentAdminAccess();
  const canUpdate = hasPermission(access, "settings", ACTION_BITS.update);
  const canUpload = canUpdate && hasPermission(access, "media", ACTION_BITS.create);

  const query = useSettings();
  const { trigger: updateSettings } = useUpdateSettings();
  const [saving, setSaving] = useState(false);
  const [form] = Form.useForm<SettingsFormValues>();
  const values = Form.useWatch([], form) as SettingsFormValues | undefined;

  const settings = query.data?.settings ?? NO_SETTINGS;
  const saved = useMemo(() => settingsToForm(settings), [settings]);
  const changeCount = changedSettings(settings, values ?? {}).length;
  const dirty = changeCount > 0;
  // What the site will show, including the values that stand in for empty fields.
  const preview = resolveSiteSettings(Object.entries(values ?? {}).map(([key, value]) => ({ key, value: String(value ?? "") })));

  // Newly loaded values replace the old ones, except in the fields someone is editing.
  const shownRef = useRef(saved);
  useEffect(() => {
    if (!query.data) return;
    const shown = shownRef.current;
    shownRef.current = saved;
    form.setFieldsValue(Object.fromEntries(
      Object.entries(saved).filter(([key]) => form.getFieldValue(key) === shown[key])));
  }, [form, query.data, saved]);

  useEffect(() => {
    if (!dirty) return;
    const warn = (event: BeforeUnloadEvent) => event.preventDefault();
    window.addEventListener("beforeunload", warn);
    return () => window.removeEventListener("beforeunload", warn);
  }, [dirty]);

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

  const confirmLeave = (tab: WorkspaceTabItem) => {
    if (tab.key === "general" || !dirty) return true;
    modal.confirm({
      title: dict.admin.unsavedTitle,
      content: dict.admin.unsavedDesc,
      okText: dict.admin.discardChanges,
      cancelText: dict.admin.stayOnPage,
      okButtonProps: { danger: true },
      onOk: () => router.push(tab.href),
    });
    return false;
  };

  const save = async () => {
    const changes = changedSettings(settings, form.getFieldsValue());
    if (!canUpdate || changes.length === 0) return;
    setSaving(true);
    try {
      const result = await updateSettings(changes);
      form.setFieldsValue(settingsToForm(result.settings));
      message.success(labels.saveSuccess);
      // The values are stored by now. This only brings what is on screen and the server copy up to date.
      await Promise.allSettled([query.mutate(), mutate(PUBLIC_SETTINGS_PATH), refreshPublicSettings()]);
    } catch (error) {
      message.error(getApiErrorMessage(error, dict.common.errorOccurred));
    } finally {
      setSaving(false);
    }
  };

  const urlRule: FormRule = {
    validator: (_, value) => !value?.trim() || isHttpUrl(value)
      ? Promise.resolve()
      : Promise.reject(new Error(t("Nhập địa chỉ đầy đủ, bắt đầu bằng https://", "Enter a full address starting with https://"))),
  };
  const emailRule: FormRule = { type: "email", message: dict.adminUsers.emailInvalid };

  const latest = settings.reduce<SettingItem | undefined>(
    (newest, item) => item.updatedAt && (!newest || Date.parse(item.updatedAt) > Date.parse(newest.updatedAt)) ? item : newest,
    undefined,
  );

  return (
    <div className="w-full min-w-0 max-w-5xl space-y-5">
      <AdminWorkspaceTabs
        tabs={settingsTabs}
        activeKey="general"
        access={access}
        onBeforeNavigate={confirmLeave}
      />

      <AdminPageHeader title={labels.generalTitle} subtitle={labels.generalSubtitle} />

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
      ) : query.data && (
        <Form<SettingsFormValues>
          form={form}
          layout="vertical"
          initialValues={saved}
          onFinish={() => void save()}
          disabled={!canUpdate || saving}
          noValidate
          validateTrigger="onBlur"
          scrollToFirstError={{ focus: true, block: "center" }}
          className="space-y-6"
        >
          <SettingsSection title={labels.siteIdentityTitle} description={labels.siteIdentityDesc}>
            <Form.Item
              name="site.name"
              label={labels.siteNameLabel}
              rules={[{ required: true, whitespace: true, message: t("Vui lòng nhập tên trang web.", "Please enter the site name.") }]}
            >
              <Input maxLength={150} />
            </Form.Item>
            <Form.Item name="site.tagline" label={labels.siteTaglineLabel} extra={t("Hiện cạnh logo.", "Shown next to the logo.")}>
              <Input maxLength={300} />
            </Form.Item>
            <Form.Item name="site.description" label={t("Mô tả website", "Website description")} extra={t("Hiện ở chân trang.", "Shown in the footer.")}>
              <Input.TextArea autoSize={{ minRows: 3, maxRows: 8 }} maxLength={1000} showCount />
            </Form.Item>
            <Form.Item name="site.logo_url" label="Logo" rules={[urlRule]}
              extra={t("Nên dùng ảnh vuông nền trong suốt. Để trống để dùng biểu tượng chiếc lá.", "A square image with a transparent background works best. Leave empty to use the leaf.")}>
              <ImageField label="Logo" canUpload={canUpload} />
            </Form.Item>
            <Form.Item name="site.favicon_url" label={t("Biểu tượng trên tab trình duyệt", "Browser tab icon")} rules={[urlRule]} className="mb-0!"
              extra={t("Ảnh vuông, từ 48 × 48 px.", "A square image, 48 × 48 px or larger.")}>
              <ImageField label={t("Biểu tượng tab", "Tab icon")} canUpload={canUpload} />
            </Form.Item>
          </SettingsSection>

          <SettingsSection
            title={t("Liên hệ", "Contact")}
            description={t("Các địa chỉ hiện trên trang Liên hệ, FAQ và trang chính sách.", "Addresses shown on the contact, FAQ and policy pages.")}
          >
            <Form.Item name="site.contact_email" label={labels.contactEmailLabel} rules={[{ required: true, message: dict.adminUsers.emailRequired }, emailRule]}>
              <Input type="email" maxLength={320} />
            </Form.Item>
            <div className="grid grid-cols-1 gap-x-4 md:grid-cols-2">
              <Form.Item name="site.editorial_email" label={t("Email ban biên tập", "Editorial email")} rules={[emailRule]} className="md:mb-0!"
                extra={t("Để trống để dùng email liên hệ ở trên.", "Leave empty to use the contact email above.")}>
                <Input type="email" maxLength={320} placeholder={preview.contactEmail} />
              </Form.Item>
              <Form.Item name="site.security_email" label={t("Email báo lỗi bảo mật", "Security email")} rules={[emailRule]} className="mb-0!"
                extra={t("Để trống để dùng email liên hệ ở trên.", "Leave empty to use the contact email above.")}>
                <Input type="email" maxLength={320} placeholder={preview.contactEmail} />
              </Form.Item>
            </div>
          </SettingsSection>

          <SettingsSection
            title={t("Mạng xã hội", "Social networks")}
            description={t("Mỗi trang có địa chỉ sẽ hiện một biểu tượng ở chân trang. Ô trống thì ẩn.", "Each page with an address gets an icon in the footer. Empty ones are hidden.")}
          >
            <div className="grid grid-cols-1 gap-x-4 md:grid-cols-2">
              {SOCIAL_FIELDS.map(({ name, label, icon, placeholder }) => (
                <Form.Item key={name} name={name} label={label} rules={[urlRule]} className="last:mb-0!">
                  <Input type="url" prefix={icon} maxLength={2000} placeholder={placeholder} allowClear />
                </Form.Item>
              ))}
            </div>
          </SettingsSection>

          <SettingsSection
            title={t("Thành viên và bình luận", "Members and comments")}
            description={t("Những gì độc giả được làm trên trang.", "What readers can do on the site.")}
          >
            <SwitchField
              name="content.registration_enabled"
              title={t("Cho phép đăng ký", "Allow registration")}
              description={t("Khi tắt, nút đăng ký bị ẩn. Người đã có tài khoản vẫn đăng nhập được.", "When off, the sign-up buttons are hidden. People with an account can still sign in.")}
            />
            <SwitchField
              name="content.comments_enabled"
              title={t("Cho phép bình luận", "Allow comments")}
              description={t("Khi tắt, không ai gửi được bình luận mới. Bình luận cũ vẫn hiện.", "When off, nobody can add a comment. Existing comments stay visible.")}
            />
            <SwitchField
              name="content.comments_require_approval"
              disabled={!canUpdate || saving || values?.["content.comments_enabled"] === false}
              title={t("Duyệt bình luận trước khi hiện", "Approve comments first")}
              description={<>
                {t("Bình luận mới chờ ở trang ", "New comments wait on the ")}
                <Link href="/admin/comments" className="font-medium text-primary-ink! underline underline-offset-2">{t("Bình luận", "Comments")}</Link>
                {t(". Bình luận của người có quyền duyệt hiện ngay.", " page. Comments by moderators appear at once.")}
              </>}
            />
            <div className="pt-4">
              <Form.Item
                name="reader.monthly_goal"
                label={t("Mục tiêu đọc mỗi tháng", "Monthly reading goal")}
                extra={t("Dùng cho vòng tiến độ ở trang Bài viết của tôi.", "Used by the progress ring on the My posts page.")}
                rules={[{ required: true, type: "integer", min: 1, max: 1000, message: t("Nhập số nguyên từ 1 đến 1.000.", "Enter a whole number from 1 to 1,000.") }]}
                className="mb-0!"
              >
                <InputNumber min={1} max={1000} precision={0} suffix={t("bài", "posts")} className="h-10! w-40! items-center" />
              </Form.Item>
            </div>
          </SettingsSection>

          <SettingsSection
            title={t("Tìm kiếm và chia sẻ", "Search and sharing")}
            description={t("Cách trang hiện trên Google và khi gửi liên kết qua mạng xã hội.", "How the site looks on Google and when its link is shared.")}
          >
            <Form.Item name="seo.default_title" label={t("Tiêu đề mặc định", "Default title")}
              extra={t("Để trống để dùng tên trang web.", "Leave empty to use the site name.")}>
              <Input maxLength={200} placeholder={preview.siteName} />
            </Form.Item>
            <Form.Item name="seo.default_description" label={t("Mô tả mặc định", "Default description")}
              extra={t("Nên dưới 160 ký tự. Để trống để dùng mô tả website.", "Best kept under 160 characters. Leave empty to use the website description.")}>
              <Input.TextArea autoSize={{ minRows: 2, maxRows: 6 }} maxLength={500} showCount placeholder={preview.description} />
            </Form.Item>
            <Form.Item name="seo.share_image_url" label={t("Ảnh khi chia sẻ", "Sharing image")} rules={[urlRule]}
              extra={t("Nên dùng ảnh ngang 1200 × 630 px.", "A 1200 × 630 px landscape image works best.")}>
              <ImageField label={t("Ảnh khi chia sẻ", "Sharing image")} wide canUpload={canUpload} />
            </Form.Item>
            <div className="mb-5 rounded-xl bg-(--surface-muted) p-4">
              <p className="m-0 mb-2 text-xs text-text-secondary">{t("Xem trước kết quả tìm kiếm", "Search result preview")}</p>
              <p className="m-0 text-[13px] text-text-secondary">{preview.siteName}</p>
              <p className="m-0 mt-0.5 line-clamp-1 text-lg leading-snug text-blue-800 wrap-anywhere dark:text-blue-300">{preview.defaultTitle}</p>
              <p className="m-0 mt-1 line-clamp-2 text-[13px] leading-relaxed text-text-secondary wrap-anywhere">{preview.defaultDescription}</p>
            </div>
            <SwitchField
              name="seo.indexing_enabled"
              title={t("Cho công cụ tìm kiếm lập chỉ mục", "Let search engines index the site")}
              description={t("Tắt khi trang đang thử nghiệm để không xuất hiện trên Google.", "Turn off while the site is being tested to keep it out of Google.")}
            />
          </SettingsSection>

          {latest && (
            <p className="m-0 text-right text-[13px] text-text-secondary">
              {dict.common.lastUpdated}: {new Date(latest.updatedAt).toLocaleString(locale === "vi" ? "vi-VN" : "en-US", { dateStyle: "medium", timeStyle: "short" })}
              {latest.updatedByName && ` · ${latest.updatedByName}`}
            </p>
          )}

          {dirty && (
            <div role="region" aria-label={dict.admin.unsavedTitle}
              className="sticky bottom-[max(0.75rem,env(safe-area-inset-bottom))] z-20 flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-primary-ink/35 bg-(--surface-card) px-4 py-3 shadow-[0_5px_30px_rgb(15_23_42/14%)]">
              <span aria-live="polite" className="flex items-center gap-2.5 text-sm">
                <span aria-hidden className="size-2 rounded-full bg-amber-600" />
                {changeCount} {t("thay đổi chưa lưu", changeCount === 1 ? "unsaved change" : "unsaved changes")}
              </span>
              <div className="flex gap-2 max-sm:w-full">
                <Button icon={<UndoOutlined />} onClick={() => form.setFieldsValue(saved)} className="min-h-11! max-sm:flex-1">
                  {dict.admin.discardChanges}
                </Button>
                <Button type="primary" htmlType="submit" icon={<SaveOutlined />} loading={saving} className="min-h-11! max-sm:flex-1">
                  {labels.saveSettings}
                </Button>
              </div>
            </div>
          )}
        </Form>
      )}
    </div>
  );
}
