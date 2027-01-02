import { describe, expect, test } from "bun:test";
import { escapeXml, jsonForScript, pageMetadata, plainExcerpt } from "../../src/Client/libs/seo";

describe("text for search engines", () => {
  test("removes Markdown and cuts at a word", () => {
    expect(plainExcerpt("# Tiêu đề\n\n![ảnh](a.png) Xem [bài này](/x) **ngay**\n```js\ncode\n```")).toBe("Tiêu đề Xem bài này ngay");
    const text = plainExcerpt("một hai ba ".repeat(40), 50);
    expect(text.length).toBeLessThanOrEqual(50);
    expect(text).toMatch(/(một|hai|ba)…$/);
  });

  test("content cannot leave its element", () => {
    expect(jsonForScript({ headline: "</script><script>alert(1)</script>" })).not.toContain("<");
    expect(JSON.parse(jsonForScript({ a: "<b>" }))).toEqual({ a: "<b>" });
    expect(escapeXml("<a href=\"x\">&'\u0001")).toBe("&lt;a href=&quot;x&quot;&gt;&amp;&apos;");
  });

  test("a post gets its own address, picture and dates", () => {
    const meta = pageMetadata({
      title: "T", description: "D", path: "/posts/a", siteName: "S", image: "https://x/y.png",
      article: { publishedTime: "2027-01-01T00:00:00Z", tags: ["t"] },
    });
    expect(meta.title).toEqual({ absolute: "T" });
    expect(meta.alternates?.canonical).toBe("/posts/a");
    expect(meta.openGraph).toMatchObject({ type: "article", images: ["https://x/y.png"], publishedTime: "2027-01-01T00:00:00Z" });
    expect(meta.twitter).toMatchObject({ card: "summary_large_image" });
    expect(pageMetadata({ title: "T", description: "D", path: "/", siteName: "S" }).twitter).toMatchObject({ card: "summary" });
  });
});
