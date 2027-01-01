import { describe, expect, test } from "bun:test";
import {
  hasPostEditorUnsavedChanges,
  slugifyTitle,
  statusAfterSave,
} from "../../src/Client/services/postFormHelpers";

describe("post editor helpers", () => {
  test("slugifyTitle normalizes Vietnamese diacritics cleanly", () => {
    expect(slugifyTitle("Thói quen đọc sách 15 phút!")).toBe("thoi-quen-doc-sach-15-phut");
    expect(slugifyTitle("Định hướng & Kiến trúc")).toBe("dinh-huong-kien-truc");
    expect(slugifyTitle("  Bài viết   mới -- 2026  ")).toBe("bai-viet-moi-2026");
    expect(slugifyTitle("")).toBe("");
  });

  test("saving without the publish permission keeps the status of the post", () => {
    for (const status of ["draft", "published", "archived"]) {
      expect(statusAfterSave("keep", status)).toBe(status);
      expect(statusAfterSave("draft", status)).toBe("draft");
      expect(statusAfterSave("publish", status)).toBe("published");
    }
  });

  test("hasPostEditorUnsavedChanges detects modifications in title, content, or taxonomy", () => {
    const base = {
      title: "A",
      slug: "a",
      summary: "",
      content: "Body",
      status: "draft",
      categoryId: 1,
      tagIds: [2],
      seriesIds: [3],
      isFeatured: false,
    };

    expect(hasPostEditorUnsavedChanges(base, { ...base })).toBe(false);
    expect(hasPostEditorUnsavedChanges(base, { ...base, title: "B" })).toBe(true);
    expect(hasPostEditorUnsavedChanges(base, { ...base, slug: "b" })).toBe(true);
    expect(hasPostEditorUnsavedChanges(base, { ...base, summary: "Summary" })).toBe(true);
    expect(hasPostEditorUnsavedChanges(base, { ...base, content: "Updated" })).toBe(true);
    expect(hasPostEditorUnsavedChanges(base, { ...base, status: "published" })).toBe(true);
    expect(hasPostEditorUnsavedChanges(base, { ...base, categoryId: 2 })).toBe(true);
    expect(hasPostEditorUnsavedChanges(base, { ...base, tagIds: [2, 4] })).toBe(true);
    expect(hasPostEditorUnsavedChanges(base, { ...base, seriesIds: [] })).toBe(true);
    expect(hasPostEditorUnsavedChanges(base, { ...base, isFeatured: true })).toBe(true);
  });

  test("hasPostEditorUnsavedChanges treats equivalent arrays and missing/empty optional fields as unchanged", () => {
    const initial = {
      title: "Hello",
      slug: "hello",
      summary: "",
      content: "Body",
      status: "published",
      categoryId: undefined,
      tagIds: [3, 1],
      seriesIds: [],
      isFeatured: false,
    };
    const current = {
      title: "Hello",
      slug: "hello",
      summary: undefined,
      content: "Body",
      status: "published",
      categoryId: undefined,
      tagIds: ["1", "3"],
      seriesIds: undefined,
      isFeatured: false,
    };

    expect(hasPostEditorUnsavedChanges(initial, current)).toBe(false);
  });
});
