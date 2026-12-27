"use client";

import { TaxonomyWorkspace } from "../_taxonomy/TaxonomyWorkspace";
import { createTagExport } from "@/services/tagExport";
import {
  useCreateTag,
  useUpdateTag,
  useDeleteTag,
  useDeleteManyTags,
} from "@/services/tagService";

export default function TagsPage() {
  const { trigger: create } = useCreateTag();
  const { trigger: update } = useUpdateTag();
  const { trigger: remove } = useDeleteTag();
  const { trigger: removeMany } = useDeleteManyTags();

  return (
    <TaxonomyWorkspace
      kind="tags"
      createExport={createTagExport}
      save={({ name, isActive, slug, description }, id) => {
        const fields = { name, slug, description };
        return id ? update({ ...fields, id, isActive }) : create(fields);
      }}
      remove={(id) => remove(id)}
      removeMany={(ids) => removeMany(ids)}
    />
  );
}
