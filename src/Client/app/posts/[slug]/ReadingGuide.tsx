import { useEffect, useState } from "react";
import { ArrowUpOutlined, DownOutlined, OrderedListOutlined } from "@ant-design/icons";
import type { ArticleHeading } from "@/libs/articleHeadings";
import { useLanguage } from "@/contexts/LanguageContext";

export function ReadingGuide({ headings }: { headings: ArticleHeading[] }) {
  const { dict } = useLanguage();
  const [open, setOpen] = useState(false);
  const [active, setActive] = useState("");
  const [progress, setProgress] = useState(0);
  const firstLevel = Math.min(3, ...headings.map(heading => heading.level));

  useEffect(() => {
    const body = document.getElementById("article-content");
    if (!body) return;
    const sections = headings.map(heading => document.getElementById(heading.id));
    // The browser can resolve a deep link only once the fetched article is mounted.
    const hash = window.location.hash.slice(1);
    if (hash === "comments" || headings.some(heading => heading.id === hash)) {
      document.getElementById(hash)?.scrollIntoView({ behavior: "instant" });
    }
    let frame = 0;
    const update = () => {
      frame = 0;
      const bounds = body.getBoundingClientRect();
      const read = (window.innerHeight - bounds.top) / Math.max(1, bounds.height);
      setProgress(Math.max(0, Math.min(100, Math.round(read * 100))));
      let visible = sections[0];
      for (const section of sections) {
        if (!section || section.getBoundingClientRect().top > 140) break;
        visible = section;
      }
      setActive(visible?.id ?? "");
    };
    const schedule = () => { if (!frame) frame = requestAnimationFrame(update); };
    const observer = new ResizeObserver(schedule);
    observer.observe(body);
    window.addEventListener("scroll", schedule, { passive: true });
    window.addEventListener("resize", schedule);
    schedule();
    return () => {
      observer.disconnect();
      cancelAnimationFrame(frame);
      window.removeEventListener("scroll", schedule);
      window.removeEventListener("resize", schedule);
    };
  }, [headings]);

  useEffect(() => {
    const outline = document.getElementById("article-outline");
    const current = outline?.querySelector('[aria-current="location"]');
    if (!outline || !current || !outline.clientHeight) return;
    const item = current.getBoundingClientRect();
    const list = outline.getBoundingClientRect();
    if (item.bottom > list.bottom) outline.scrollTop += item.bottom - list.bottom;
    else if (item.top < list.top) outline.scrollTop -= list.top - item.top;
  }, [active, open]);

  const label = dict.postDetail.tableOfContents;
  return (
    <>
      <div aria-hidden className="pointer-events-none fixed inset-x-0 top-16 z-50 h-[3px] sm:top-[76px]">
        <div className="h-full origin-left bg-primary-ink" style={{ transform: `scaleX(${progress / 100})` }} />
      </div>
      <nav aria-label={label} className={`rounded-2xl border border-(--border-subtle) bg-(--surface-card) px-4 shadow-2xs lg:sticky lg:top-28 lg:p-5 xl:p-6 ${headings.length ? "" : "hidden lg:block"}`}>
        <div className="flex items-center justify-between gap-2">
          <h2 className="hidden items-center gap-2.5 text-lg font-bold tracking-tight lg:flex">
            <OrderedListOutlined aria-hidden className="text-primary-ink" />{headings.length ? label : dict.reports.progress}
          </h2>
          <button type="button" aria-expanded={open} aria-controls="article-outline" onClick={() => setOpen(!open)}
            className="flex min-h-14 w-full cursor-pointer items-center gap-2 text-left text-sm font-semibold lg:hidden">
            <OrderedListOutlined aria-hidden className="text-base text-primary-ink" />{label}
            <DownOutlined aria-hidden className={`ml-auto text-xs ${open ? "rotate-180" : ""}`} />
          </button>
        </div>
        <ol id="article-outline" className={`max-h-[38vh] overflow-y-auto pb-3 lg:mt-3 lg:block lg:pb-0 ${open ? "" : "hidden"}`}>
          {headings.map(({ id, label: title, level }, index) => (
            <li key={id}>
              <a href={`#${id}`} aria-current={id === active ? "location" : undefined}
                onClick={() => setOpen(false)}
                className={`flex min-h-11 items-start gap-3 rounded-xl px-3 py-3 text-sm leading-5 font-medium text-text-secondary! hover:bg-(--surface-muted)! aria-[current]:bg-(--primary-light)! aria-[current]:font-semibold aria-[current]:text-primary-ink! ${level > firstLevel + 1 ? "ml-4" : ""}`}>
                <span aria-hidden className="text-[13px] font-semibold tabular-nums">{String(index + 1).padStart(2, "0")}</span>
                <span className="wrap-anywhere">{title}</span>
              </a>
            </li>
          ))}
        </ol>
        <div className="mt-3 hidden items-center justify-between gap-2 border-t border-(--border-subtle) pt-2 text-[13px] lg:flex">
          <span className="font-semibold text-primary-ink tabular-nums">{progress}% {dict.postDetail.readProgress}</span>
          <a href="#article-top" className="inline-flex min-h-11 items-center gap-1.5 font-medium text-text-secondary! hover:text-primary-ink!"><ArrowUpOutlined aria-hidden />{dict.postDetail.backToTop}</a>
        </div>
      </nav>
    </>
  );
}
