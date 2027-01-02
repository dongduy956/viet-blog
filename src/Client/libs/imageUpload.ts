export const IMAGE_TYPES = ["image/jpeg", "image/png", "image/webp", "image/gif"];
export const MAX_MEDIA_SIZE = 10 * 1024 * 1024;

export const isUploadableImage = (file: Pick<File, "type" | "size">) =>
    IMAGE_TYPES.includes(file.type) && file.size > 0 && file.size <= MAX_MEDIA_SIZE;

export interface FailedImage {
    name: string;
    /** The file itself is not acceptable, so sending it again does not help. */
    invalid: boolean;
    error?: unknown;
}

/** Uploads one file at a time because each request can carry 10 MB. One failure does not stop the rest. */
export async function uploadImages(
    files: File[],
    upload: (file: File) => Promise<{ url: string }>,
    onProgress?: (current: number) => void,
) {
    const urls: string[] = [];
    const failed: FailedImage[] = [];
    for (const [index, file] of files.entries()) {
        onProgress?.(index + 1);
        if (!isUploadableImage(file)) {
            failed.push({ name: file.name, invalid: true });
            continue;
        }
        try {
            urls.push((await upload(file)).url);
        } catch (error) {
            failed.push({ name: file.name, invalid: false, error });
        }
    }
    return { urls, failed };
}
