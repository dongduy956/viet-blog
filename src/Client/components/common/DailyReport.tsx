"use client";

import { DownloadOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { dailyCsv, dailyRows, type DailyColumn } from "@/libs/dailyReport";

export function DailyReport({ columns, filename }: { columns: DailyColumn[]; filename: string }) {
  const { dict: { reports }, locale } = useLanguage();
  const rows = dailyRows(columns);
  if (!rows.length) return null;

  function download() {
    const file = new Blob([dailyCsv(reports.date, columns)], { type: "text/csv;charset=utf-8" });
    const link = document.createElement("a");
    link.href = URL.createObjectURL(file);
    link.download = `${filename}-${rows[0].date}-${rows[rows.length - 1].date}.csv`;
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 1000);
  }

  const format = new Intl.NumberFormat(locale === "vi" ? "vi-VN" : "en-US");
  return (
    <section className="relative min-w-0 rounded-2xl border border-slate-200 bg-white p-4 text-xs text-slate-700 dark:border-slate-800 dark:bg-[#131922] dark:text-slate-200">
      <button type="button" onClick={download}
        className="absolute right-3 top-3 inline-flex cursor-pointer items-center justify-center gap-1.5 min-h-[40px] sm:min-h-[34px] rounded-lg bg-[#235c52] px-3 py-2 text-xs font-bold text-white transition-colors hover:bg-[#1b4941] dark:bg-[#2a6f63] dark:hover:bg-[#358376]">
        <DownloadOutlined />{reports.download}
      </button>
      <details>
        <summary className="cursor-pointer py-1.5 pr-32 text-sm font-bold">
          {reports.daily}
          <span className="ml-2 inline-block text-xs font-normal text-slate-500 dark:text-slate-400">
            {rows[0].date} – {rows[rows.length - 1].date} UTC
          </span>
        </summary>
        <div className="mt-4 max-h-80 overflow-auto">
          <table className="w-full text-right tabular-nums" aria-label={reports.daily}>
            <thead className="sticky top-0 z-10">
              <tr>
                <th scope="col" className="sticky left-0 bg-slate-100 p-2 text-left dark:bg-slate-800">{reports.date}</th>
                {columns.map(column => <th key={column.label} scope="col" className="min-w-28 bg-slate-100 p-2 dark:bg-slate-800">{column.label}</th>)}
              </tr>
            </thead>
            <tbody>
              {rows.reverse().map(row => (
                <tr key={row.date} className="border-b border-slate-100 hover:bg-slate-50 dark:border-slate-800 dark:hover:bg-slate-800">
                  <th scope="row" className="sticky left-0 bg-white p-2 text-left whitespace-nowrap dark:bg-[#131922]">{row.date}</th>
                  {row.values.map((value, index) => (
                    <td key={columns[index].label} className="p-2">{value == null ? "—" : format.format(value)}</td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </details>
    </section>
  );
}
