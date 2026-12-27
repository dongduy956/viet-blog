import { useMemo } from "react";
import { usePrivateApi, type CategoryCatalog, type TagCatalog, type SeriesCatalog, type TagProfileMessage } from "@/libs/api";
import { normalizeApiData } from "@/libs/api/normalize";
import { CATEGORIES_PATH } from "./categoryService";
import { TAGS_PATH } from "./tagService";
import { SERIES_PATH } from "./seriesService";
import type { TaxonomyExportFilters } from "./taxonomyExport";

export const taxonomyPaths = {
  categories: CATEGORIES_PATH,
  tags: TAGS_PATH,
  series: SERIES_PATH,
};

export interface TaxonomyRow extends TagProfileMessage {
  parentId?: number;
  parentName?: string;
  sortOrder?: number;
  coverMediaId?: number;
}

type Catalog = CategoryCatalog | TagCatalog | SeriesCatalog;

function rows(data?: Catalog): TaxonomyRow[] {
  if (!data) return [];
  const catalog = normalizeApiData(data);
  if ("categories" in catalog) return catalog.categories ?? [];
  if ("tags" in catalog) return catalog.tags ?? [];
  return (catalog.series ?? []).map(({ title, ...rest }) => ({ ...rest, name: title }));
}

export function useTaxonomyCatalog(
  kind: keyof typeof taxonomyPaths,
  filters: Pick<TaxonomyExportFilters, "search" | "isActive">,
  after?: string,
  enabled = true,
) {
  const params = new URLSearchParams({ limit: "50" });
  if (after) params.set("after", after);
  if (filters.search?.trim()) params.set("search", filters.search.trim());
  if (filters.isActive !== undefined) params.set("isActive", String(filters.isActive));

  const query = usePrivateApi<Catalog>(enabled ? `${taxonomyPaths[kind]}?${params}` : null, {
    keepPreviousData: false,
  });
  const items = useMemo(() => rows(query.data), [query.data]);
  return {
    items,
    next: query.data?.after,
    error: query.error,
    loading: query.isLoading,
    validating: query.isValidating,
    refresh: query.mutate,
  };
}
