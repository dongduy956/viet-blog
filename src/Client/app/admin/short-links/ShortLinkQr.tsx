import { useRef } from "react";
import { App, Button, Modal, QRCode } from "antd";
import { CopyOutlined, DownloadOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { shortLinkAddress, type ShortLink } from "@/services/shortLinkService";
import styles from "./shortLinks.module.css";

export function useCopyShortLink() {
  const { message } = App.useApp();
  const { dict: { adminShortLinks: t } } = useLanguage();
  return async (link: Pick<ShortLink, "shortUrl" | "code">) => {
    try {
      await navigator.clipboard.writeText(shortLinkAddress(link));
      message.success(t.copied);
    } catch {
      message.error(t.copyFailed);
    }
  };
}

interface Props {
  link: Pick<ShortLink, "shortUrl" | "code">;
  title: string;
  onClose: () => void;
}

export function ShortLinkQr({ link, title, onClose }: Props) {
  const { dict: { adminShortLinks: t } } = useLanguage();
  const copy = useCopyShortLink();
  const code = useRef<HTMLDivElement>(null);
  const address = shortLinkAddress(link);

  function download() {
    const anchor = document.createElement("a");
    anchor.href = code.current?.querySelector("canvas")?.toDataURL("image/png") ?? "";
    anchor.download = `qr-${link.code}.png`;
    anchor.click();
  }

  return (
    <Modal open centered width={400} title={title} footer={null} onCancel={onClose}>
      <div className={styles.qr}>
        {/* Drawn large for print and always dark on white, which every scanner can read. */}
        <div ref={code} className={styles.qrCode}>
          <QRCode value={address} size={1024} marginSize={4} errorLevel="M" color="#000000" bgColor="#ffffff"
            bordered={false} style={{ width: "100%", height: "auto" }} role="img" aria-label={`${t.qr}: ${address}`} />
        </div>
        <strong className={styles.address}>{address}</strong>
        <p>{t.qrHint}</p>
        <div className={styles.qrActions}>
          <Button type="primary" icon={<CopyOutlined />} onClick={() => void copy(link)}>{t.copy}</Button>
          <Button icon={<DownloadOutlined />} onClick={download}>{t.download}</Button>
        </div>
      </div>
    </Modal>
  );
}
