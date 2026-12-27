"use client";

import { TaxonomyWorkspace } from "../_taxonomy/TaxonomyWorkspace";
import { createSeriesExport } from "@/services/seriesExport";
import {
  useCreateSeries,
  useUpdateSeries,
  useDeleteSeries,
  useDeleteManySeries,
} from "@/services/seriesService";

export default function SeriesPage() {
  const { trigger: create } = useCreateSeries();
  const { trigger: update } = useUpdateSeries();
  const { trigger: remove } = useDeleteSeries();
  const { trigger: removeMany } = useDeleteManySeries();

  return (
    <TaxonomyWorkspace
      kind="series"
      createExport={createSeriesExport}
      save={({ name, isActive, slug, description, coverMediaId }, id) => {
        const fields = { title: name, slug, description, coverMediaId };
        return id ? update({ ...fields, id, isActive }) : create(fields);
      }}
      remove={(id) => remove(id)}
      removeMany={(ids) => removeMany(ids)}
    />
  );
}
