import { describe, expect, test } from "bun:test";
import type { PostDto } from "../../src/Client/libs/api";
import {
  hasPostEditorUnsavedChanges, mapFormValuesToUpdatePayload, mapPostToFormValues, postState, publicationTime, statusAfterSave,
} from "../../src/Client/services/postFormHelpers";
import { readDraft, removeDraft, storeDraft } from "../../src/Client/services/postDrafts";

const now = Date.parse("2027-01-02T00:00:00Z");

describe("publication of a post", () => {
  test("a published post with a later time is scheduled", () => {
    expect(postState({ status: "published", publishedAt: "2027-01-03T00:00:00Z" }, now)).toBe("scheduled");
    expect(postState({ status: "PUBLISHED", publishedAt: "2027-01-01T00:00:00Z" }, now)).toBe("published");
    expect(postState({ status: "archived", publishedAt: "2027-01-03T00:00:00Z" }, now)).toBe("archived");
    expect(postState({ status: "draft", publishedAt: null }, now)).toBe("draft");
  });

  test("sends a time only when the person publishes", () => {
    const later = "2027-01-03T00:00:00.000Z";
    expect(publicationTime("publish", later, "draft")).toBe(later);
    expect(publicationTime("publish", undefined, "draft")).toBeUndefined();
    expect(publicationTime("publish", undefined, "published")).toBeUndefined();
    for (const action of ["draft", "keep", "archive"] as const)
      expect(publicationTime(action, later, "scheduled")).toBeUndefined();
  });

  test("clearing the time of a scheduled post publishes it now", () => {
    expect(new Date(publicationTime("publish", undefined, "scheduled")!).getTime()).toBeLessThan(now);
  });

  test("the editor shows the time of a scheduled post and sends cover and SEO text", () => {
    const publishedAt = new Date(Date.now() + 86_400_000).toISOString();
    const values = mapPostToFormValues({
      id: 1, title: "A", slug: "a", content: "B", status: "published", publishedAt, coverMediaId: 7, seoTitle: "S", seoDescription: "D",
    } as PostDto);
    expect(values).toMatchObject({ publishAt: publishedAt, coverMediaId: 7, seoTitle: "S", seoDescription: "D" });
    expect(mapFormValuesToUpdatePayload(1, { ...values, seoTitle: "  ", coverMediaId: undefined }))
      .toMatchObject({ coverMediaId: 0, seoTitle: "", seoDescription: "D" });
  });

  test("notices changes of the new fields, but not another spelling of the same time", () => {
    const base = { title: "A", publishAt: "2027-01-03T00:00:00Z" };
    expect(hasPostEditorUnsavedChanges(base, { ...base, publishAt: "2027-01-03T00:00:00.000Z" })).toBe(false);
    for (const change of [{ publishAt: undefined }, { coverMediaId: 3 }, { seoTitle: "x" }, { seoDescription: "x" }])
      expect(hasPostEditorUnsavedChanges(base, { ...base, ...change })).toBe(true);
  });

  test("archiving has its own status", () => {
    expect(statusAfterSave("archive", "published")).toBe("archived");
  });
});

describe("unsaved text in the browser", () => {
  const fake = (limit = Infinity) => {
    const items = new Map<string, string>();
    return () => ({
      get length() { return items.size; },
      key: (index: number) => [...items.keys()][index] ?? null,
      getItem: (key: string) => items.get(key) ?? null,
      setItem: (key: string, value: string) => { if (value.length > limit) throw new Error("full"); items.set(key, value); },
      removeItem: (key: string) => void items.delete(key),
    });
  };
  const draft = { values: { title: "Nháp", status: "published" }, savedAt: now, baseUpdatedAt: "" };

  test("belongs to one person and one post, without the status", () => {
    const store = fake();
    expect(storeDraft(1, "5", draft, store)).toBe(true);
    expect(readDraft(1, "5", store, now)?.values).toEqual({ title: "Nháp" });
    expect(readDraft(2, "5", store, now)).toBeNull();
    expect(readDraft(1, undefined, store, now)).toBeNull();
    removeDraft(1, "5", store);
    expect(readDraft(1, "5", store, now)).toBeNull();
  });

  test("is dropped after 30 days, when it is broken, and when there is no room", () => {
    const store = fake();
    storeDraft(1, "5", draft, store);
    storeDraft(1, "6", draft, store);
    store().setItem("post_draft:1:7", "{");
    store().setItem("other", "kept");
    expect(readDraft(1, "5", store, now + 31 * 86_400_000)).toBeNull();
    expect(store().length).toBe(1);
    expect(storeDraft(1, "5", draft, fake(5))).toBe(false);
  });
});
