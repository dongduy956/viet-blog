import { describe, expect, test } from "bun:test";
import { articleHeadings, outlineHeadings } from "../../src/Client/libs/articleHeadings";
import { inlineText, parseInline } from "../../src/Client/libs/markdownInline";
import { readList } from "../../src/Client/libs/markdownList";
import { isUploadableImage } from "../../src/Client/services/mediaService";

const text = (value: string) => ({ type: "text" as const, text: value });

describe("links and images in posts", () => {
  test("links keep the text around them", () => {
    expect(parseInline('Xem [trang **chủ**](https://a.vn/x_(y)?q=1 "Mẹo") nhé')).toEqual([
      text("Xem "),
      { type: "link", href: "https://a.vn/x_(y)?q=1", title: "Mẹo", children: [text("trang "), { type: "strong", children: [text("chủ")] }] },
      text(" nhé"),
    ]);
    expect(parseInline("**[a](/b)** và [c](<#d>)")).toEqual([
      { type: "strong", children: [{ type: "link", href: "/b", title: undefined, children: [text("a")] }] },
      text(" và "),
      { type: "link", href: "#d", title: undefined, children: [text("c")] },
    ]);
  });

  test("an image can stand alone or inside a link", () => {
    const image = { type: "image" as const, src: "/uploads/a.png", alt: "Ảnh", title: undefined };
    expect(parseInline("![Ảnh](/uploads/a.png)")).toEqual([image]);
    expect(parseInline("[![Ảnh](/uploads/a.png)](https://a.vn)")).toEqual([
      { type: "link", href: "https://a.vn", title: undefined, children: [image] },
    ]);
  });

  test.each([
    "[x](javascript:alert(1))", "[x](JAVASCRIPT:alert(1))", "[x](data:text/html,hi)", "![x](data:image/svg+xml;base64,AA)",
    "[x](example.com)", "[x]()", "[x] (/a)", "mảng[0] và (ghi chú)", "[chưa xong](/a",
  ])("%s stays as it was written", value => {
    expect(inlineText(parseInline(value))).toBe(value);
    expect(parseInline(value).every(part => part.type === "text")).toBe(true);
  });

  test("code is not a link", () => {
    expect(parseInline("`[a](/b)`")).toEqual([{ type: "code", text: "[a](/b)" }]);
  });

  test("an old post with a large embedded image still opens", () => {
    const src = `data:image/png;base64,${"A".repeat(8_000_000)}`;
    expect(parseInline(`![a](${src}) hết`)).toEqual([{ type: "image", src, alt: "a", title: undefined }, text(" hết")]);
  });

  test("the outline shows the text of a link only", () => {
    expect(articleHeadings("## Dùng [Docker](https://docker.com) **nhanh**")[0]).toMatchObject({ id: "dung-docker-nhanh", label: "Dùng Docker nhanh" });
  });
});

test("only images that the library accepts are uploaded", () => {
  expect(isUploadableImage({ type: "image/png", size: 10 * 1024 * 1024 })).toBe(true);
  expect(isUploadableImage({ type: "image/png", size: 10 * 1024 * 1024 + 1 })).toBe(false);
  expect(isUploadableImage({ type: "image/svg+xml", size: 10 })).toBe(false);
});

describe("text styles", () => {
  // Written as HTML to keep the cases short.
  const html = (value: string) => {
    const show = (parts: ReturnType<typeof parseInline>): string => parts.map(part =>
      "children" in part ? `<${part.type}>${show(part.children)}</${part.type}>` : part.type === "image" ? "" : part.text).join("");
    return show(parseInline(value));
  };

  test.each([
    ["**đậm** *nghiêng* ~~bỏ~~ <u>gạch</u>", "<strong>đậm</strong> <em>nghiêng</em> <del>bỏ</del> <u>gạch</u>"],
    ["H~2~O và x^2^", "H<sub>2</sub>O và x<sup>2</sup>"],
    ["***cả hai***", "<strong><em>cả hai</em></strong>"],
    ["**a *b* c** rồi *a **b** c*", "<strong>a <em>b</em> c</strong> rồi <em>a <strong>b</strong> c</em>"],
    ["**a *b***", "<strong>a <em>b</em></strong>"],
    ["<u>**a** ~~b~~</u>", "<u><strong>a</strong> <del>b</del></u>"],
    ["_nghiêng_ và __đậm__", "<em>nghiêng</em> và <strong>đậm</strong>"],
  ])("%s", (value, expected) => expect(html(value)).toBe(expected));

  test.each(["2 * 3 * 4", "snake_case_name và đồ_án_x", "khoảng ~10 đến ~20 phút", "**chưa đóng", "a ** b ** c", "<u>mở", "****", "2^10 và 3^2"])(
    "%s stays as it was written", value => expect(html(value)).toBe(value));
});

describe("lists", () => {
  const read = (value: string) => readList(value.split("\n"), 0);
  const item = (line: string, more = {}) => ({ lines: [line], done: undefined, lists: [], ...more });

  test("numbered lists keep their first number", () => {
    expect(read("3. ba\n4. bốn\n\n5. năm\n\nhết")).toEqual({ list: { ordered: true, start: 3, items: [item("ba"), item("bốn"), item("năm")] }, next: 4 });
  });

  test("lists can be inside each other", () => {
    expect(read("1. a\n   - b\n     - c\n   - d\n2. e\n   tiếp")!.list).toEqual({ ordered: true, start: 1, items: [
      item("a", { lists: [{ ordered: false, start: 1, items: [
        item("b", { lists: [{ ordered: false, start: 1, items: [item("c")] }] }), item("d")] }] }),
      { lines: ["e", "tiếp"], done: undefined, lists: [] },
    ] });
  });

  test("another kind of list is a list of its own", () => {
    expect(read("- a\n1. b")).toMatchObject({ list: { ordered: false }, next: 1 });
    expect(read("- a\n  1. b\n  - c")!.list.items[0].lists.map(list => list.ordered)).toEqual([true, false]);
  });

  test("tasks know whether they are done", () => {
    expect(read("- [ ] a\n- [x] b\n- [c] d")!.list.items.map(entry => [entry.done, entry.lines[0]])).toEqual([[false, "a"], [true, "b"], [undefined, "[c] d"]]);
  });

  test("code and plain text end the list", () => {
    expect(read("1. a\n   ```sh\n   ls")!.next).toBe(1);
    expect(read("- a\nb")!.next).toBe(1);
    expect(read("- a\n\n  b")!.next).toBe(1);
    expect(read("**đậm** chữ")).toBeUndefined();
    expect(read("-5 độ")).toBeUndefined();
  });
});

test("small headings are headings, but not all are in the outline", () => {
  const headings = articleHeadings("## a\n#### b\n##### c\n###### d");
  expect(headings.map(heading => heading.level)).toEqual([2, 4, 5, 6]);
  expect(outlineHeadings(headings).map(heading => heading.label)).toEqual(["a", "b"]);
});
