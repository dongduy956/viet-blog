import { useState } from "react";
import { Button, Input, Upload } from "antd";
import { PictureOutlined, UploadOutlined } from "@ant-design/icons";
import { MediaImage } from "@/components/common/MediaImage";
import { useLanguage } from "@/contexts/LanguageContext";
import { useImageUpload } from "@/hooks/useImageUpload";
import { IMAGE_TYPES } from "@/libs/imageUpload";
import { isHttpUrl } from "@/libs/settingsForm";

interface ImageFieldProps {
  /** Filled in by Form.Item. */
  id?: string;
  value?: string;
  onChange?: (value: string) => void;
  label: string;
  wide?: boolean;
  canUpload: boolean;
}

/** An image address with a preview. The image is uploaded to the media library or already somewhere on the web. */
export function ImageField({ id, value = "", onChange, label, wide = false, canUpload }: ImageFieldProps) {
  const { locale } = useLanguage();
  const t = (vi: string, en: string) => locale === "vi" ? vi : en;
  const { upload, uploading } = useImageUpload();
  const [brokenUrl, setBrokenUrl] = useState("");
  const url = value.trim();
  const broken = url !== "" && url === brokenUrl;

  const send = async (file: File) => {
    const [uploaded] = await upload([file], label);
    if (uploaded) onChange?.(uploaded);
  };

  return (
    <div className="flex flex-wrap items-start gap-4 sm:flex-nowrap">
      <div className={`relative grid shrink-0 place-items-center overflow-hidden rounded-xl border border-(--border-subtle) bg-(--surface-muted) text-xl text-text-secondary ${wide ? "h-20 w-38" : "size-20"}`}>
        {isHttpUrl(url) && !broken ? (
          <MediaImage fill sizes={wide ? "152px" : "80px"} src={url} alt={label} onError={() => setBrokenUrl(url)}
            className={wide ? "object-cover" : "object-contain p-2"} />
        ) : <PictureOutlined aria-hidden />}
      </div>
      <div className="min-w-0 flex-1 basis-60 space-y-2">
        <Input id={id} type="url" allowClear maxLength={2000} placeholder="https://" value={value}
          onChange={(event) => onChange?.(event.target.value)} />
        {canUpload && (
          <Upload accept={IMAGE_TYPES.join(",")} showUploadList={false}
            beforeUpload={(file) => { void send(file); return Upload.LIST_IGNORE; }}>
            <Button icon={<UploadOutlined />} loading={uploading}>{t("Tải ảnh lên", "Upload image")}</Button>
          </Upload>
        )}
        {broken && (
          <p role="status" className="m-0 text-xs text-amber-700 dark:text-amber-400">
            {t("Không xem trước được ảnh này. Hãy kiểm tra lại địa chỉ.", "This image cannot be previewed. Check the address.")}
          </p>
        )}
      </div>
    </div>
  );
}
