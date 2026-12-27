import { useId, useState } from "react";
import { CheckOutlined, DownOutlined, ReloadOutlined, SlidersOutlined } from "@ant-design/icons";
import { Drawer } from "antd";
import { useLanguage } from "@/contexts/LanguageContext";
import { PublicRequestState } from "@/components/public/PublicRequestState";

export type FilterKey = "category" | "tag" | "time" | "duration";

export interface FilterGroup {
  key: FilterKey;
  title: string;
  selected: string[];
  options: { value: string; label: string; count?: number }[];
}

interface SearchFiltersProps {
  groups: FilterGroup[];
  onToggle: (key: FilterKey, value: string) => void;
  onReset: () => void;
  count: number;
  error?: unknown;
  onRetry: () => void;
}

function FilterOptions({ groups, onToggle, error, onRetry }: SearchFiltersProps) {
  const radioName = useId();
  return (
    <div className="divide-y divide-(--border-subtle)">
      {Boolean(error) && <PublicRequestState error={error} onRetry={onRetry} />}
      {groups.map(({ key, title, selected, options }) => options.length > 0 && (
        <details key={key} open className="group/filter py-3">
          <summary className="flex min-h-9 cursor-pointer list-none items-center justify-between text-[15px] font-semibold hover:text-primary dark:hover:text-emerald-300 [&::-webkit-details-marker]:hidden">
            {title}
            <DownOutlined aria-hidden className="text-[11px] text-slate-500 transition-transform group-open/filter:rotate-180 dark:text-slate-400" />
          </summary>
          <div className="mt-1">
            {options.map(({ value, label, count }) => {
              const radio = key === "time";
              const checked = radio ? value === (selected[0] ?? "all") : selected.includes(value);
              return (
                <label key={value} className={`flex min-h-11 cursor-pointer items-center gap-3 text-sm hover:text-primary lg:min-h-9 dark:hover:text-emerald-300 ${checked ? "font-semibold text-primary dark:text-emerald-300" : "text-slate-700 dark:text-slate-300"}`}>
                  <input type={radio ? "radio" : "checkbox"} name={radio ? radioName : undefined} value={value}
                    checked={checked} onChange={() => onToggle(key, value)} className="peer sr-only" />
                  <span aria-hidden className={`grid size-[17px] shrink-0 place-items-center border peer-focus-visible:ring-2 peer-focus-visible:ring-primary peer-focus-visible:ring-offset-2 ${radio ? "rounded-full" : "rounded-[5px]"} ${checked ? "border-primary bg-primary text-white" : "border-slate-300 dark:border-slate-500"}`}>
                    {checked && (radio ? <span className="size-1.5 rounded-full bg-white" /> : <CheckOutlined className="text-[11px]" />)}
                  </span>
                  <span className="min-w-0 wrap-anywhere">{label}</span>
                  {count !== undefined && <span className="ml-auto rounded-md bg-(--surface-muted) px-2 py-0.5 text-xs font-medium text-slate-600 tabular-nums dark:text-slate-300">{count}</span>}
                </label>
              );
            })}
          </div>
        </details>
      ))}
    </div>
  );
}

export function SearchFilters(props: SearchFiltersProps) {
  const { dict } = useLanguage();
  const [open, setOpen] = useState(false);
  const heading = (
    <span className="flex items-center gap-2.5">
      <SlidersOutlined aria-hidden className="text-lg text-primary dark:text-emerald-300" />
      {dict.search.filterTitle}{props.count > 0 && ` (${props.count})`}
    </span>
  );
  const reset = (
    <button type="button" onClick={props.onReset} disabled={!props.count}
      className="inline-flex min-h-10 cursor-pointer items-center gap-1.5 text-[13px] font-medium text-primary hover:underline disabled:cursor-default disabled:text-slate-500 disabled:no-underline dark:text-emerald-300 dark:disabled:text-slate-400">
      <ReloadOutlined aria-hidden />{dict.search.clearAll}
    </button>
  );

  return (
    <>
      <aside className="hidden rounded-2xl border border-(--border-subtle) bg-(--surface-card) px-5 pb-2 shadow-2xs lg:block">
        <div className="flex items-center justify-between border-b border-(--border-subtle) py-3">
          <h2 className="text-lg font-bold">{heading}</h2>
          {reset}
        </div>
        <FilterOptions {...props} />
      </aside>
      <button type="button" onClick={() => setOpen(true)} aria-haspopup="dialog"
        className="flex h-11 cursor-pointer items-center justify-center rounded-xl border border-(--border-subtle) bg-(--surface-card) px-3 text-sm font-semibold lg:hidden">
        {heading}
      </button>
      <Drawer title={heading} extra={reset} placement="left" open={open} onClose={() => setOpen(false)}
        size="min(92vw, 380px)" styles={{ body: { paddingBlock: 0 } }}
        footer={
          <button type="button" onClick={() => setOpen(false)} className="h-11 w-full cursor-pointer rounded-xl bg-primary font-semibold text-white hover:bg-(--primary-hover)">
            {dict.search.showResults}
          </button>
        }>
        <FilterOptions {...props} />
      </Drawer>
    </>
  );
}
