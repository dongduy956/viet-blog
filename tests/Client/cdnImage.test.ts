import { describe, expect, test } from "bun:test";
import { cdnImageLoader, isCdnImage } from "../../src/Client/libs/cdnImage";

const url = "https://res.cloudinary.com/demo/image/upload/v17/vietblog/abc.jpg";

describe("CDN images", () => {
    test("asks the CDN for the width and the best format", () => {
        expect(cdnImageLoader({ src: url, width: 384 }))
            .toBe("https://res.cloudinary.com/demo/image/upload/c_limit,w_384,f_auto,q_auto/v17/vietblog/abc.jpg");
    });

    test("only resizes still images stored on the CDN", () => {
        expect(isCdnImage(url)).toBe(true);
        for (const other of [
            "http://localhost:5103/uploads/a.png",
            "/images/avatar-placeholder.svg",
            "blob:http://localhost:3000/1",
            "https://example.com/?u=https://res.cloudinary.com/demo/image/upload/v1/a.jpg",
            url.replace(".jpg", ".gif"),
        ]) expect(isCdnImage(other)).toBe(false);
    });
});
