"use client";

import { useEffect, useRef, useState } from "react";
import { Alert, App, Button, Empty, Input, Modal, Skeleton } from "antd";
import { DeleteOutlined, PictureOutlined, UploadOutlined } from "@ant-design/icons";
import { ACTION_BITS, hasPermission } from "@/app/admin/_layout/permissions";
import { useCurrentAdminAccess } from "@/app/admin/_layout/useAdminAccess";
import { useLanguage } from "@/contexts/LanguageContext";
import { useMediaUrls } from "@/hooks/usePublicPostViews";
import { getApiErrorMessage } from "@/libs/api/base";
import { MediaImage } from "@/components/common/MediaImage";
import { IMAGE_TYPES, isUploadableImage, useMediaFiles, useUploadMedia, type MediaFileListItem } from "@/services/mediaService";

/** Form field for the cover image. The value is the ID of a file in the media library. */
export function CoverField({ value, onChange, disabled, onUploadingChange }: {
  onUploadingChange: (busy: boolean) => void;
  value?: number | null;
  onChange?: (id: number | undefined) => void;
  disabled?: boolean;
}) {
  const { locale } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const access = useCurrentAdminAccess();
  const canUpload = hasPermission(access, "media", ACTION_BITS.create);
  const canBrowse = hasPermission(access, "media", ACTION_BITS.read);
  const picker = useRef<HTMLInputElement>(null);
  const urls = useMediaUrls(value ? [value] : []);
  const upload = useUploadMedia();
  // A new file is shown at once, without asking the server for its address.
  const [uploaded, setUploaded] = useState<{ id: number; url: string }>();
  const [open, setOpen] = useState(false);
  const [error, setError] = useState("");
  const url = value ? uploaded?.id === value ? uploaded.url : urls.data?.[value] : undefined;

  async function send(file: File) {
    if (!isUploadableImage(file)) {
      setError(t("Hãy chọn ảnh JPG, PNG, WebP hoặc GIF, tối đa 10 MB.", "Choose a JPG, PNG, WebP or GIF image of up to 10 MB."));
      return;
    }
    setError("");
    onUploadingChange(true);
    try {
      const result = await upload.trigger({ file });
      setUploaded({ id: result.id, url: result.url });
      onChange?.(result.id);
    } catch (failure) {
      setError(getApiErrorMessage(failure, t("Chưa tải được ảnh lên.", "The image was not uploaded.")));
    } finally {
      onUploadingChange(false);
    }
  }

  const busy = disabled || upload.isMutating;
  return (
    <div className="space-y-3">
      <div className="relative grid aspect-video place-items-center overflow-hidden rounded-xl border border-(--border-subtle) bg-(--surface-muted) text-text-secondary">
        {url
          ? <MediaImage fill sizes="(min-width: 1024px) 384px, 100vw" src={url} alt={t("Ảnh bìa hiện tại", "Current cover image")} className="size-full object-cover" />
          : value && urls.isLoading ? <Skeleton.Image active />
          : <span className="flex flex-col items-center gap-2 px-4 text-center text-[13px]"><PictureOutlined aria-hidden className="text-2xl" />
            {value ? t("Không tìm thấy tệp ảnh này", "This image was not found") : t("Chưa có ảnh bìa", "No cover image yet")}</span>}
      </div>
      <div className="flex flex-wrap gap-2">
        {canUpload && <>
          <input ref={picker} type="file" accept={IMAGE_TYPES.join(",")} hidden onChange={event => {
            const file = event.target.files?.[0];
            event.target.value = "";
            if (file) void send(file);
          }} />
          <Button icon={<UploadOutlined />} disabled={busy} loading={upload.isMutating} onClick={() => picker.current?.click()}>{t("Tải ảnh lên", "Upload")}</Button>
        </>}
        {canBrowse && <Button icon={<PictureOutlined />} disabled={busy} onClick={() => setOpen(true)}>{t("Chọn từ thư viện", "Media library")}</Button>}
        {!!value && <Button type="text" danger icon={<DeleteOutlined />} disabled={busy} onClick={() => onChange?.(undefined)}>{t("Gỡ ảnh", "Remove")}</Button>}
      </div>
      {error && <p role="alert" className="m-0 text-[13px] font-medium text-red-700 dark:text-red-300">{error}</p>}
      {open && <CoverLibrary onClose={() => setOpen(false)} onPick={file => {
        setUploaded({ id: file.id, url: file.url });
        onChange?.(file.id);
        setOpen(false);
      }} />}
    </div>
  );
}

function CoverLibrary({ onPick, onClose }: { onPick: (file: MediaFileListItem) => void; onClose: () => void }) {
  const { locale, dict } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const { message } = App.useApp();
  const [input, setInput] = useState("");
  const [search, setSearch] = useState("");
  const [pages, setPages] = useState<string[]>([]);
  const query = useMediaFiles({ limit: 24, search: search || undefined, after: pages.at(-1) });
  const images = (query.data?.files ?? []).filter(file => IMAGE_TYPES.includes(file.mimeType));

  useEffect(() => {
    if (input.trim() === search) return;
    const timer = setTimeout(() => { setSearch(input.trim()); setPages([]); }, 300);
    return () => clearTimeout(timer);
  }, [input, search]);

  return (
    <Modal open onCancel={onClose} footer={null} width={820} title={t("Chọn ảnh bìa", "Choose a cover image")}>
      <div className="space-y-4">
        <Input.Search allowClear autoFocus value={input} onChange={event => setInput(event.target.value)}
          aria-label={t("Tìm theo tên tệp", "Search by file name")} placeholder={t("Tìm theo tên tệp", "Search by file name")} />
        {query.error ? <Alert type="error" showIcon title={dict.common.cannotLoadData} action={<Button size="small" onClick={() => void query.mutate()}>{dict.common.retry}</Button>} />
          : query.isLoading ? <Skeleton active paragraph={{ rows: 6 }} />
          : images.length ? (
            <ul className="m-0 grid max-h-[55vh] list-none grid-cols-2 gap-3 overflow-y-auto p-1 sm:grid-cols-3 md:grid-cols-4">
              {images.map(file => {
                const name = file.altText || file.originalFileName || file.fileName;
                return (
                  <li key={file.id}>
                    <button type="button" aria-label={t(`Chọn ảnh ${name}`, `Choose ${name}`)}
                      onClick={() => { onPick(file); message.success(t("Đã chọn ảnh bìa. Hãy lưu bài viết.", "Cover chosen. Save the post to keep it.")); }}
                      className="w-full cursor-pointer overflow-hidden rounded-xl border border-(--border-subtle) bg-(--surface-card) text-left hover:border-primary focus-visible:outline-2 focus-visible:outline-primary-ink">
                      <MediaImage width={192} height={108} src={file.url} alt="" loading="lazy" className="aspect-video w-full bg-(--surface-muted) object-cover" />
                      <span className="block truncate px-2.5 py-2 text-[13px]">{name}</span>
                    </button>
                  </li>
                );
              })}
            </ul>
          ) : <Empty description={search ? dict.admin.noResults : t("Trang này không có ảnh", "No images on this page")} />}
        {(pages.length > 0 || query.data?.after) && (
          <div className="flex justify-end gap-2">
            <Button disabled={!pages.length || query.isValidating} onClick={() => setPages(list => list.slice(0, -1))}>{t("Trang trước", "Previous")}</Button>
            <Button disabled={!query.data?.after || query.isValidating} onClick={() => setPages(list => [...list, query.data!.after!])}>{t("Trang sau", "Next")}</Button>
          </div>
        )}
      </div>
    </Modal>
  );
}
