import { describe, expect, test } from "bun:test";
import { articleHeadings } from "../../src/Client/libs/articleHeadings";

describe("article navigation", () => {
  test("links correspond to visible headings and skip fenced code", () => {
    expect(articleHeadings("# Sức khỏe\n```sh\n## ignored\n```\n## **Đọc tiếp**")).toEqual([
      { line: 0, id: "suc-khoe", label: "Sức khỏe", level: 1 },
      { line: 4, id: "doc-tiep", label: "Đọc tiếp", level: 2 },
    ]);
  });

  test("a heading with a link is listed by its text", () => {
    expect(articleHeadings("## Xem [tài liệu](https://example.com/a_(b)) ![](/a.png)")).toEqual([
      { line: 0, id: "xem-tai-lieu", label: "Xem tài liệu", level: 2 },
    ]);
  });

  test("keeps anchors unique for repeated titles and reserved targets", () => {
    const headings = articleHeadings("## Đọc\n### Đọc\n# Doc-2\n## Comments\n# 文");
    expect(headings.map(item => item.id)).toEqual(["doc", "doc-2", "doc-2-2", "comments-2", "section"]);
  });
});
