import { describe, expect, test } from "bun:test";
import {
  buildTagOptions,
  buildSeriesOptions,
  buildCategoryOptions,
  resolveTagDisplayLabel,
  resolveSeriesDisplayLabel,
  mapPostToFormValues,
  mapFormValuesToCreatePayload,
  mapFormValuesToUpdatePayload,
} from "../../src/Client/services/postFormHelpers";
import type { PostDto } from "../../src/Client/libs/api/types";

describe("postFormHelpers - buildTagOptions", () => {
  test("merges API tags and editing post tags without duplicates", () => {
    const apiTags = [
      { id: 1, name: "Next.js" },
      { id: 2, name: "React" },
    ];
    const editingTags = [
      { id: 2, name: "React" },
      { id: 3, name: "TypeScript" },
    ];

    const options = buildTagOptions(apiTags, editingTags);

    expect(options).toEqual([
      { label: "#Next.js", value: 1, name: "Next.js" },
      { label: "#React", value: 2, name: "React" },
      { label: "#TypeScript", value: 3, name: "TypeScript" },
    ]);
  });

  test("handles empty or null/undefined tag lists gracefully", () => {
    expect(buildTagOptions(null, null)).toEqual([]);
    expect(buildTagOptions(undefined, undefined)).toEqual([]);
    expect(buildTagOptions([], [])).toEqual([]);
    expect(buildTagOptions([{ id: null, name: "Invalid" }, { id: 1, name: null }], null)).toEqual([]);
  });
});

describe("postFormHelpers - buildSeriesOptions", () => {
  test("merges API series and editing post series without duplicates", () => {
    const apiSeries = [
      { id: 10, title: "Lập trình C# cơ bản" },
      { id: 20, title: "Microservices với .NET" },
    ];
    const editingSeries = [
      { id: 20, title: "Microservices với .NET" },
      { id: 30, title: "Học gRPC toàn tập" },
    ];

    const options = buildSeriesOptions(apiSeries, editingSeries);

    expect(options).toEqual([
      { label: "Lập trình C# cơ bản", value: 10, title: "Lập trình C# cơ bản" },
      { label: "Microservices với .NET", value: 20, title: "Microservices với .NET" },
      { label: "Học gRPC toàn tập", value: 30, title: "Học gRPC toàn tập" },
    ]);
  });

  test("handles empty or null/undefined series lists gracefully", () => {
    expect(buildSeriesOptions(null, null)).toEqual([]);
    expect(buildSeriesOptions(undefined, undefined)).toEqual([]);
    expect(buildSeriesOptions([], [])).toEqual([]);
    expect(buildSeriesOptions([{ id: null, title: "Invalid" }, { id: 10, title: null }], null)).toEqual([]);
  });
});

describe("postFormHelpers - buildCategoryOptions", () => {
  test("merges API categories and editing post category", () => {
    const apiCategories = [
      { id: 100, name: "Công nghệ" },
      { id: 101, name: "Đời sống" },
    ];
    const editingCategory = { id: 102, name: "Khoa học" };

    const options = buildCategoryOptions(apiCategories, editingCategory);

    expect(options).toEqual([
      { label: "Công nghệ", value: 100, name: "Công nghệ" },
      { label: "Đời sống", value: 101, name: "Đời sống" },
      { label: "Khoa học", value: 102, name: "Khoa học" },
    ]);
  });
});

describe("postFormHelpers - resolveTagDisplayLabel", () => {
  const tagMap = new Map<number, string>([
    [1, "Next.js"],
    [2, "React"],
  ]);

  test("displays tag name with '#' when found in tagMap", () => {
    expect(resolveTagDisplayLabel(1, undefined, tagMap)).toBe("#Next.js");
    expect(resolveTagDisplayLabel(2, "Anything", tagMap)).toBe("#React");
  });

  test("uses raw label with '#' prefix if not found in map but label is a valid string", () => {
    expect(resolveTagDisplayLabel(99, "Golang", tagMap)).toBe("#Golang");
    expect(resolveTagDisplayLabel(99, "#Golang", tagMap)).toBe("#Golang");
  });

  test("formats as '#Thẻ <id>' when label is numeric ID string or missing, avoiding raw ID exposure", () => {
    expect(resolveTagDisplayLabel(123, "123", tagMap)).toBe("#Thẻ 123");
    expect(resolveTagDisplayLabel(123, undefined, tagMap)).toBe("#Thẻ 123");
    expect(resolveTagDisplayLabel("456", "456", tagMap)).toBe("#Thẻ 456");
  });
});

describe("postFormHelpers - resolveSeriesDisplayLabel", () => {
  const seriesMap = new Map<number, string>([
    [10, "Lập trình Web"],
    [20, "Học Docker"],
  ]);

  test("displays series title without emoji prefix when found in seriesMap", () => {
    expect(resolveSeriesDisplayLabel(10, undefined, seriesMap)).toBe("Lập trình Web");
    expect(resolveSeriesDisplayLabel(20, "Old Label", seriesMap)).toBe("Học Docker");
  });

  test("uses raw label without emoji prefix if not in map but label is string", () => {
    expect(resolveSeriesDisplayLabel(99, "Kubernetes Pro", seriesMap)).toBe("Kubernetes Pro");
    expect(resolveSeriesDisplayLabel(99, "📚 Kubernetes Pro", seriesMap)).toBe("Kubernetes Pro");
  });

  test("formats as 'Series #<id>' when label is numeric ID string or missing, avoiding raw ID exposure", () => {
    expect(resolveSeriesDisplayLabel(88, "88", seriesMap)).toBe("Series #88");
    expect(resolveSeriesDisplayLabel(88, undefined, seriesMap)).toBe("Series #88");
    expect(resolveSeriesDisplayLabel("99", "99", seriesMap)).toBe("Series #99");
  });
});

describe("postFormHelpers - mapPostToFormValues", () => {
  test("extracts tagIds, seriesIds and other form fields from PostDto correctly", () => {
    const post: PostDto = {
      id: "42",
      authorId: 1,
      title: "Bài viết test",
      slug: "bai-viet-test",
      summary: "Tóm tắt bài viết",
      content: "Nội dung bài viết",
      status: "PUBLISHED",
      contentType: "markdown",
      readingTimeMinutes: 5,
      viewCount: 100,
      isFeatured: true,
      category: { id: "5", name: "Backend", slug: "backend" },
      tags: [
        { id: "1", name: "C#", slug: "csharp" },
        { id: "2", name: ".NET", slug: "dotnet" },
      ],
      series: [
        { id: "10", title: "Series 1", slug: "series-1" },
        { id: "20", title: "Series 2", slug: "series-2" },
      ],
      createdAt: "2026-09-24T00:00:00Z",
      updatedAt: "2026-09-24T00:00:00Z",
    };

    const formValues = mapPostToFormValues(post);

    expect(formValues).toEqual({
      id: "42",
      title: "Bài viết test",
      slug: "bai-viet-test",
      summary: "Tóm tắt bài viết",
      content: "Nội dung bài viết",
      status: "published",
      categoryId: 5,
      tagIds: [1, 2],
      seriesIds: [10, 20],
      isFeatured: true,
      coverMediaId: undefined,
      seoTitle: "",
      seoDescription: "",
      publishAt: undefined,
      contentType: "markdown",
    });
  });

  test("handles post without category, tags or series", () => {
    const post: PostDto = {
      id: "1",
      authorId: 1,
      title: "Đơn giản",
      slug: "don-gian",
      content: "Content",
      status: "draft",
      readingTimeMinutes: 1,
      viewCount: 0,
      isFeatured: false,
      createdAt: "2026-09-24T00:00:00Z",
      updatedAt: "2026-09-24T00:00:00Z",
    };

    const formValues = mapPostToFormValues(post);

    expect(formValues.categoryId).toBeUndefined();
    expect(formValues.tagIds).toEqual([]);
    expect(formValues.seriesIds).toEqual([]);
    expect(formValues.summary).toBe("");
  });
});

describe("postFormHelpers - mapFormValuesToCreatePayload & UpdatePayload", () => {
  test("creates valid CreatePostRequest with normalized number arrays for tagIds and seriesIds", () => {
    const values = {
      title: "New Post",
      slug: "new-post",
      summary: "New summary",
      status: "published",
      content: "New content",
      categoryId: "7",
      tagIds: ["1", "2", 3] as any,
      seriesIds: ["10", 20] as any,
      isFeatured: true,
    };

    const payload = mapFormValuesToCreatePayload(values);

    expect(payload).toEqual({
      title: "New Post",
      slug: "new-post",
      summary: "New summary",
      status: "published",
      content: "New content",
      categoryId: 7,
      isFeatured: true,
      contentType: "markdown",
      coverMediaId: 0,
      seoTitle: "",
      seoDescription: "",
      publishAt: undefined,
      tagIds: [1, 2, 3],
      seriesIds: [10, 20],
    });
  });

  test("creates valid UpdatePostRequest with proper IDs", () => {
    const values = {
      title: "Updated Post",
      slug: "updated-post",
      summary: "Updated summary",
      content: "Updated content",
      status: "published",
      categoryId: 9,
      tagIds: [1, 5],
      seriesIds: [10, 30],
      isFeatured: false,
    };

    const payload = mapFormValuesToUpdatePayload("42", values);

    expect(payload).toEqual({
      id: 42,
      title: "Updated Post",
      slug: "updated-post",
      summary: "Updated summary",
      content: "Updated content",
      status: "published",
      categoryId: 9,
      isFeatured: false,
      // Zero and empty text clear the fields on the server.
      coverMediaId: 0,
      seoTitle: "",
      seoDescription: "",
      publishAt: undefined,
      tagIds: [1, 5],
      seriesIds: [10, 30],
    });
  });
});
