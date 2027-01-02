"use client";

import Image, { type ImageProps } from "next/image";
import { cdnImageLoader, isCdnImage } from "@/libs/cdnImage";

type MediaImageProps = Omit<ImageProps, "src" | "loader" | "unoptimized"> & { src: string };

/** Shows an uploaded image. With `fill`, pass `sizes` so the browser does not fetch a full-width image. */
export function MediaImage({ src, alt, ...props }: MediaImageProps) {
    return isCdnImage(src)
        ? <Image {...props} src={src} alt={alt} loader={cdnImageLoader} />
        : <Image {...props} src={src} alt={alt} unoptimized />;
}
