import { useCallback, useState } from "react";
import { App } from "antd";
import { useLanguage } from "@/contexts/LanguageContext";
import { getApiErrorMessage } from "@/libs/api";
import { uploadImages } from "@/libs/imageUpload";
import { uploadMedia } from "@/services/mediaService";

let nextKey = 0;

/** Uploads images to the media library, tells the user how it goes and returns the addresses that worked. */
export function useImageUpload() {
    const { message } = App.useApp();
    const { locale } = useLanguage();
    const vi = locale === "vi";
    const [pending, setPending] = useState(0);

    const upload = useCallback(async (files: File[], altText?: string) => {
        const key = `image-upload-${nextKey++}`;
        setPending(count => count + 1);
        try {
            const { urls, failed } = await uploadImages(files, file => uploadMedia({ file, altText }), current =>
                void message.open({
                    key, type: "loading", duration: 0,
                    content: vi ? `Đang tải ảnh ${current}/${files.length}...` : `Uploading image ${current} of ${files.length}...`,
                }));
            message.destroy(key);

            const names = (invalid: boolean) =>
                failed.filter(item => item.invalid === invalid).map(item => item.name).join(", ");
            const invalid = names(true);
            const notSent = names(false);
            if (invalid) message.error(vi
                ? `Chỉ hỗ trợ ảnh JPG, PNG, WebP, GIF tối đa 10 MB: ${invalid}`
                : `Only JPG, PNG, WebP and GIF images up to 10 MB are supported: ${invalid}`, 6);
            if (notSent) {
                const reason = getApiErrorMessage(
                    failed.find(item => !item.invalid)?.error, vi ? "Vui lòng thử lại." : "Please try again.");
                message.error(vi
                    ? `Không tải lên được ${notSent}. ${reason}`
                    : `Could not upload ${notSent}. ${reason}`, 6);
            }
            return urls;
        } finally {
            setPending(count => count - 1);
        }
    }, [message, vi]);

    return { upload, uploading: pending > 0 };
}
