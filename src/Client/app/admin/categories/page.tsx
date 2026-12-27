"use client";

import { TaxonomyWorkspace } from "../_taxonomy/TaxonomyWorkspace";
import { createCategoryExport } from "@/services/categoryExport";
import {
  useCreateCategory,
  useUpdateCategory,
  useDeleteCategory,
  useDeleteManyCategories,
} from "@/services/categoryService";

export default function CategoriesPage() {
  const { trigger: create } = useCreateCategory();
  const { trigger: update } = useUpdateCategory();
  const { trigger: remove } = useDeleteCategory();
  const { trigger: removeMany } = useDeleteManyCategories();

  return (
    <TaxonomyWorkspace
      kind="categories"
      createExport={createCategoryExport}
      save={({ name, isActive, slug, description, parentId, sortOrder }, id) => {
        const fields = { name, slug, description, parentId, sortOrder };
        return id ? update({ ...fields, id, isActive }) : create(fields);
      }}
      remove={(id) => remove(id)}
      removeMany={(ids) => removeMany(ids)}
    />
  );
}
