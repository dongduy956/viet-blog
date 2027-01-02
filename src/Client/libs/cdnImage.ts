const CDN_IMAGE = /^(https:\/\/res\.cloudinary\.com\/[^/]+\/image\/upload\/)(.+)$/;

/** Animated GIF files stay as they are because the free plan limits how many frames can be converted. */
export function isCdnImage(src: string) {
    return CDN_IMAGE.test(src) && !/\.gif$/i.test(src);
}

/** The widths come from `images` in next.config.ts. Each new width costs CDN quota, so keep that list short. */
export function cdnImageLoader({ src, width }: { src: string; width: number }) {
    return src.replace(CDN_IMAGE, `$1c_limit,w_${width},f_auto,q_auto/$2`);
}

/** A small version for components that take a plain address, such as the antd Avatar. */
export function cdnThumbnail(src?: string | null) {
    return src && isCdnImage(src) ? cdnImageLoader({ src, width: 192 }) : src || undefined;
}
