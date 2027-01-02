import type { PostDto, CreatePostRequest, UpdatePostRequest } from "../libs/api/types";

export interface OptionItem {
  label: string;
  value: number;
  name?: string;
  title?: string;
}

export function buildTagOptions(
  apiTags?: Array<{ id?: number | string | null; name?: string | null }> | null,
  editingPostTags?: Array<{ id?: number | string | null; name?: string | null }> | null
): OptionItem[] {
  const map = new Map<number, string>();
  (apiTags ?? []).forEach((t) => {
    if (t?.id != null && t?.name) {
      map.set(Number(t.id), t.name);
    }
  });
  (editingPostTags ?? []).forEach((t) => {
    if (t?.id != null && t?.name) {
      map.set(Number(t.id), t.name);
    }
  });
  return Array.from(map.entries()).map(([id, name]) => ({
    label: `#${name}`,
    value: id,
    name,
  }));
}

export function buildSeriesOptions(
  apiSeries?: Array<{ id?: number | string | null; title?: string | null }> | null,
  editingPostSeries?: Array<{ id?: number | string | null; title?: string | null }> | null
): OptionItem[] {
  const map = new Map<number, string>();
  (apiSeries ?? []).forEach((s) => {
    if (s?.id != null && s?.title) {
      map.set(Number(s.id), s.title);
    }
  });
  (editingPostSeries ?? []).forEach((s) => {
    if (s?.id != null && s?.title) {
      map.set(Number(s.id), s.title);
    }
  });
  return Array.from(map.entries()).map(([id, title]) => ({
    label: title,
    value: id,
    title,
  }));
}

export function buildCategoryOptions(
  apiCategories?: Array<{ id?: number | string | null; name?: string | null }> | null,
  editingPostCategory?: { id?: number | string | null; name?: string | null } | null
): OptionItem[] {
  const map = new Map<number, string>();
  (apiCategories ?? []).forEach((c) => {
    if (c?.id != null && c?.name) {
      map.set(Number(c.id), c.name);
    }
  });
  if (editingPostCategory?.id != null && editingPostCategory?.name) {
    map.set(Number(editingPostCategory.id), editingPostCategory.name);
  }
  return Array.from(map.entries()).map(([id, name]) => ({
    label: name,
    value: id,
    name,
  }));
}

export function resolveTagDisplayLabel(
  value: number | string,
  label: unknown,
  tagMap: Map<number, string>
): string {
  const numVal = Number(value);
  const nameFromMap = tagMap.get(numVal);
  const rawLabel = typeof label === "string" ? label : nameFromMap;
  if (nameFromMap) {
    return `#${nameFromMap}`;
  }
  if (rawLabel && !String(rawLabel).match(/^\d+$/)) {
    return rawLabel.startsWith("#") ? rawLabel : `#${rawLabel}`;
  }
  return `#Thẻ ${value}`;
}

export function resolveSeriesDisplayLabel(
  value: number | string,
  label: unknown,
  seriesMap: Map<number, string>
): string {
  const numVal = Number(value);
  const titleFromMap = seriesMap.get(numVal);
  const rawLabel = typeof label === "string" ? label : titleFromMap;
  if (titleFromMap) {
    return titleFromMap;
  }
  if (rawLabel && !String(rawLabel).match(/^\d+$/)) {
    return String(rawLabel).replace(/^\u{1F4DA}\s*/u, "");
  }
  return `Series #${value}`;
}

export function slugifyTitle(value: string): string {
  return value
    .toLowerCase()
    .normalize("NFD")
    .replace(/[\u0300-\u036f]/g, "")
    .replace(/[đĐ]/g, "d")
    .replace(/[^a-z0-9\s-]/g, "")
    .trim()
    .replace(/[\s-]+/g, "-")
    .replace(/^-+|-+$/g, "");
}

function normalizeIdArray(values?: Array<number | string>): number[] {
  if (!Array.isArray(values)) return [];
  return Array.from(
    new Set(
      values
        .map((val) => Number(val))
        .filter((num) => Number.isFinite(num)),
    ),
  ).sort((a, b) => a - b);
}

function arraysEqual(a: number[], b: number[]): boolean {
  if (a.length !== b.length) return false;
  return a.every((val, idx) => val === b[idx]);
}

const time = (value?: string | null) => value ? new Date(value).getTime() : 0;

export function hasPostEditorUnsavedChanges(
  initial: PostFormValues,
  current: PostFormValues
): boolean {
  if ((initial.title ?? "") !== (current.title ?? "")) return true;
  if ((initial.slug ?? "") !== (current.slug ?? "")) return true;
  if ((initial.summary ?? "") !== (current.summary ?? "")) return true;
  if ((initial.content ?? "") !== (current.content ?? "")) return true;
  if ((initial.status ?? "draft").toLowerCase() !== (current.status ?? "draft").toLowerCase()) {
    return true;
  }

  if (Number(initial.coverMediaId ?? 0) !== Number(current.coverMediaId ?? 0)) return true;
  if ((initial.seoTitle ?? "") !== (current.seoTitle ?? "")) return true;
  if ((initial.seoDescription ?? "") !== (current.seoDescription ?? "")) return true;
  if (time(initial.publishAt) !== time(current.publishAt)) return true;

  const initialCategory = initial.categoryId ? Number(initial.categoryId) : undefined;
  const currentCategory = current.categoryId ? Number(current.categoryId) : undefined;
  if (initialCategory !== currentCategory) return true;

  if (Boolean(initial.isFeatured) !== Boolean(current.isFeatured)) return true;

  if (!arraysEqual(normalizeIdArray(initial.tagIds), normalizeIdArray(current.tagIds))) {
    return true;
  }
  if (!arraysEqual(normalizeIdArray(initial.seriesIds), normalizeIdArray(current.seriesIds))) {
    return true;
  }

  return false;
}

export type PostSaveAction = "draft" | "publish" | "keep" | "archive";

/** People without the publish permission save with "keep", because the server refuses a new status. */
export function statusAfterSave(action: PostSaveAction, current?: string) {
  return action === "keep" ? current : action === "draft" ? "draft" : action === "archive" ? "archived" : "published";
}

export type PostState = "draft" | "scheduled" | "published" | "archived";

/** A scheduled post is a published one whose moment has not come yet. */
export function postState(post: { status?: string; publishedAt?: string | null }, now = Date.now()): PostState {
  const status = post.status?.toLowerCase();
  if (status === "archived") return "archived";
  if (status !== "published") return "draft";
  return time(post.publishedAt) > now ? "scheduled" : "published";
}

/** The server publishes at once when it is asked for a moment that has passed. */
const PUBLISH_NOW = new Date(0).toISOString();

/** What to send as the publication time. Nothing keeps the time that the post has. */
export function publicationTime(action: PostSaveAction, chosen: string | null | undefined, before: PostState) {
  if (action !== "publish") return undefined;
  if (chosen) return chosen;
  return before === "scheduled" ? PUBLISH_NOW : undefined;
}

export function mapPostToFormValues(post: PostDto) {
  return {
    id: post.id,
    title: post.title,
    slug: post.slug,
    summary: post.summary ?? "",
    content: post.content ?? "",
    status: post.status?.toLowerCase() || "published",
    categoryId: post.category?.id ? Number(post.category.id) : undefined,
    tagIds: post.tags?.map((tag) => Number(tag.id)) || [],
    seriesIds: post.series?.map((s) => Number(s.id)) || [],
    isFeatured: post.isFeatured ?? false,
    coverMediaId: post.coverMediaId || undefined,
    seoTitle: post.seoTitle ?? "",
    seoDescription: post.seoDescription ?? "",
    publishAt: postState(post) === "scheduled" ? post.publishedAt ?? undefined : undefined,
    contentType: "markdown",
  };
}

export interface PostFormValues {
  title?: string;
  slug?: string;
  summary?: string;
  content?: string;
  status?: string;
  categoryId?: number | string;
  tagIds?: Array<number | string>;
  seriesIds?: Array<number | string>;
  isFeatured?: boolean;
  coverMediaId?: number | null;
  seoTitle?: string;
  seoDescription?: string;
  /** Moment in the future at which the post appears. */
  publishAt?: string | null;
}

export function mapFormValuesToCreatePayload(values: PostFormValues): CreatePostRequest & { status: string } {
  return {
    title: values.title ?? "",
    slug: values.slug ?? "",
    summary: values.summary ?? "",
    status: values.status ?? "published",
    content: values.content ?? "",
    categoryId: values.categoryId ? Number(values.categoryId) : 0,
    isFeatured: values.isFeatured ?? false,
    contentType: "markdown",
    coverMediaId: Number(values.coverMediaId ?? 0),
    seoTitle: values.seoTitle?.trim() ?? "",
    seoDescription: values.seoDescription?.trim() ?? "",
    publishAt: values.publishAt ?? undefined,
    tagIds: Array.isArray(values.tagIds) ? values.tagIds.map(Number) : [],
    seriesIds: Array.isArray(values.seriesIds) ? values.seriesIds.map(Number) : [],
  };
}

export function mapFormValuesToUpdatePayload(
  id: number | string,
  values: PostFormValues
): UpdatePostRequest {
  return {
    id: Number(id),
    title: values.title,
    slug: values.slug,
    summary: values.summary ?? "",
    content: values.content,
    status: values.status,
    categoryId: values.categoryId ? Number(values.categoryId) : undefined,
    isFeatured: values.isFeatured,
    // Zero and empty text clear the field on the server.
    coverMediaId: Number(values.coverMediaId ?? 0),
    seoTitle: values.seoTitle?.trim() ?? "",
    seoDescription: values.seoDescription?.trim() ?? "",
    publishAt: values.publishAt ?? undefined,
    tagIds: Array.isArray(values.tagIds) ? values.tagIds.map(Number) : [],
    seriesIds: Array.isArray(values.seriesIds) ? values.seriesIds.map(Number) : [],
  };
}
