"use client";

import React, { useEffect, useMemo, useRef, useState } from "react";
import { Modal } from "antd";
import {
  ArrowRightOutlined,
  CompassOutlined,
  MoonOutlined,
  PlusOutlined,
  SearchOutlined,
  SendOutlined,
  SunOutlined,
} from "@ant-design/icons";
import { useRouter } from "next/navigation";
import {
  getAdminCommandItems,
  type AdminCommandItem,
} from "@/app/admin/_layout/menuItems";
import type { AdminAccess } from "@/app/admin/_layout/permissions";
import { useLanguage } from "@/contexts/LanguageContext";
import type { Locale } from "@/locales/dictionary";

export interface AdminCommandPaletteProps {
  open: boolean;
  onClose: () => void;
  access: AdminAccess | null;
  locale: Locale;
  isDark: boolean;
  onToggleTheme: () => void;
}

interface PaletteEntry {
  key: string;
  label: string;
  group: string;
  href?: string;
  keywords: string;
  kind: "route" | "action";
  onSelect: () => void;
  icon: React.ReactNode;
}

function getEntryIcon(item: AdminCommandItem): React.ReactNode {
  if (item.href === "/admin/posts/new") {
    return <PlusOutlined />;
  }
  if (item.href === "/admin/newsletter-subscriptions/broadcast") {
    return <SendOutlined />;
  }
  return <CompassOutlined />;
}

export function AdminCommandPalette({
  open,
  onClose,
  access,
  locale,
  isDark,
  onToggleTheme,
}: AdminCommandPaletteProps) {
  const router = useRouter();
  const { dict } = useLanguage();
  const [query, setQuery] = useState("");
  const [activeIndex, setActiveIndex] = useState(0);
  const inputRef = useRef<HTMLInputElement>(null);
  const optionRefs = useRef<Array<HTMLButtonElement | null>>([]);

  const [wasOpen, setWasOpen] = useState(open);
  if (wasOpen !== open) {
    setWasOpen(open);
    if (!open) {
      setQuery("");
      setActiveIndex(0);
    }
  }

  useEffect(() => {
    if (!open) return;

    const timer = window.setTimeout(() => {
      inputRef.current?.focus();
    }, 30);

    return () => window.clearTimeout(timer);
  }, [open]);

  const allEntries = useMemo<PaletteEntry[]>(() => {
    const routeItems = getAdminCommandItems(access, locale).map<PaletteEntry>((item) => {
      const isAction = item.key.startsWith("action-");
      return {
        key: item.key,
        label: item.label,
        group: isAction ? dict.admin.quickActionsGroup : dict.admin.pagesGroup,
        href: item.href,
        keywords: item.keywords,
        kind: isAction ? "action" : "route",
        icon: getEntryIcon(item),
        onSelect: () => {
          router.push(item.href);
          onClose();
        },
      };
    });

    const themeEntry: PaletteEntry = {
      key: "action-toggle-theme",
      label: isDark ? dict.admin.toggleThemeLight : dict.admin.toggleThemeDark,
      group: dict.admin.quickActionsGroup,
      keywords: "theme dark light mode giao dien sang toi doi mau",
      kind: "action",
      icon: isDark ? <SunOutlined /> : <MoonOutlined />,
      onSelect: () => {
        onToggleTheme();
        onClose();
      },
    };

    const quickActions = [...routeItems.filter((item) => item.kind === "action"), themeEntry];
    const pageRoutes = routeItems.filter((item) => item.kind === "route");

    return [...quickActions, ...pageRoutes];
  }, [access, dict.admin.pagesGroup, dict.admin.quickActionsGroup, dict.admin.toggleThemeDark, dict.admin.toggleThemeLight, isDark, locale, onClose, onToggleTheme, router]);

  const filteredEntries = useMemo(() => {
    const terms = query.trim().toLowerCase().split(/\s+/).filter(Boolean);
    if (terms.length === 0) return allEntries;

    return allEntries.filter((entry) => {
      const haystack = `${entry.label} ${entry.group} ${entry.href ?? ""} ${entry.keywords}`.toLowerCase();
      return terms.every((term) => haystack.includes(term));
    });
  }, [allEntries, query]);

  const { groupedEntries, orderedEntries } = useMemo(() => {
    const buckets = new Map<string, PaletteEntry[]>();
    for (const entry of filteredEntries) {
      const bucket = buckets.get(entry.group);
      if (bucket) {
        bucket.push(entry);
      } else {
        buckets.set(entry.group, [entry]);
      }
    }

    const grouped: Array<[string, Array<{ entry: PaletteEntry; flatIndex: number }>]> = [];
    const ordered: PaletteEntry[] = [];
    let runningIndex = 0;

    for (const [groupName, entries] of buckets.entries()) {
      const indexed = entries.map((entry) => {
        const flatIndex = runningIndex;
        runningIndex += 1;
        ordered.push(entry);
        return { entry, flatIndex };
      });
      grouped.push([groupName, indexed]);
    }

    return { groupedEntries: grouped, orderedEntries: ordered };
  }, [filteredEntries]);

  const [indexedResults, setIndexedResults] = useState({ query, count: orderedEntries.length });
  if (indexedResults.query !== query || indexedResults.count !== orderedEntries.length) {
    setIndexedResults({ query, count: orderedEntries.length });
    setActiveIndex(0);
  }

  useEffect(() => {
    if (!open || orderedEntries.length === 0) return;
    optionRefs.current[activeIndex]?.scrollIntoView({ block: "nearest" });
  }, [activeIndex, open, orderedEntries.length]);

  const handleKeyDown = (event: React.KeyboardEvent<HTMLDivElement>) => {
    if (event.key === "ArrowDown") {
      event.preventDefault();
      if (orderedEntries.length > 0) {
        setActiveIndex((prev) => (prev + 1) % orderedEntries.length);
      }
      return;
    }

    if (event.key === "ArrowUp") {
      event.preventDefault();
      if (orderedEntries.length > 0) {
        setActiveIndex((prev) => (prev - 1 + orderedEntries.length) % orderedEntries.length);
      }
      return;
    }

    if (event.key === "Enter") {
      if (event.target instanceof HTMLButtonElement) {
        return;
      }
      const current = orderedEntries[activeIndex];
      if (current) {
        event.preventDefault();
        current.onSelect();
      }
      return;
    }

    if (event.key === "Escape") {
      event.preventDefault();
      onClose();
    }
  };

  return (
    <Modal
      rootClassName="admin-palette"
      open={open}
      onCancel={onClose}
      footer={null}
      closable={false}
      width={560}
      destroyOnHidden
      styles={{
        container: {
          padding: 0,
          overflow: "hidden",
          borderRadius: 12,
          border: "1px solid var(--border-subtle)",
          backgroundColor: "var(--surface-card)",
        },
        body: { padding: 0 },
      }}
    >
      <div
        onKeyDown={handleKeyDown}
        className="flex flex-col bg-[var(--surface-card)] text-[var(--foreground)]"
      >
        {/* Search Input Header */}
        <div className="flex items-center gap-2.5 px-3.5 py-2.5 border-b border-[var(--border-subtle)]">
          <SearchOutlined className="text-[var(--text-secondary)] text-base flex-shrink-0" />
          <input
            ref={inputRef}
            type="text"
            value={query}
            onChange={(event) => setQuery(event.target.value)}
            placeholder={dict.admin.quickJumpPlaceholder}
            aria-label={dict.admin.quickJumpPlaceholder}
            className="flex-1 min-w-0 bg-transparent border-0 outline-none text-sm text-[var(--foreground)] placeholder:text-[var(--text-secondary)]"
          />
          <button
            type="button"
            onClick={onClose}
            aria-label={dict.common.close}
            className="min-h-[36px] px-2 rounded-md border border-[var(--border-subtle)] bg-[var(--surface-muted)] text-[11px] font-mono text-[var(--text-secondary)] hover:text-[var(--foreground)] transition-colors cursor-pointer flex-shrink-0 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
          >
            ESC
          </button>
        </div>

        {/* Results List */}
        <div
          role="listbox"
          aria-label={dict.admin.quickJump}
          className="max-h-[360px] overflow-y-auto p-2 space-y-2"
        >
          {orderedEntries.length === 0 ? (
            <div className="py-10 px-4 text-center text-[13px] text-[var(--text-secondary)]">
              {dict.admin.quickJumpEmpty}
            </div>
          ) : (
            groupedEntries.map(([groupName, groupItems]) => (
              <div key={groupName} className="space-y-1">
                <div className="px-2.5 pt-1 pb-0.5 text-[11px] font-semibold uppercase tracking-wider text-[var(--text-secondary)]">
                  {groupName}
                </div>
                {groupItems.map(({ entry, flatIndex }) => {
                  const isActive = flatIndex === activeIndex;
                  return (
                    <button
                      key={entry.key}
                      ref={(element) => {
                        optionRefs.current[flatIndex] = element;
                      }}
                      type="button"
                      role="option"
                      aria-selected={isActive}
                      onMouseEnter={() => setActiveIndex(flatIndex)}
                      onClick={entry.onSelect}
                      className={`w-full min-h-[44px] sm:min-h-[38px] px-2.5 py-2 rounded-lg flex items-center justify-between gap-3 text-left text-[13px] transition-colors cursor-pointer focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399] ${
                        isActive
                          ? "bg-[var(--primary-light)] text-[#235c52] dark:text-[#34d399] font-medium"
                          : "text-[var(--foreground)] hover:bg-[var(--surface-muted)]"
                      }`}
                    >
                      <span className="flex items-center gap-2.5 min-w-0">
                        <span
                          className={`text-sm flex-shrink-0 ${
                            isActive
                              ? "text-[#235c52] dark:text-[#34d399]"
                              : "text-[var(--text-secondary)]"
                          }`}
                        >
                          {entry.icon}
                        </span>
                        <span className="truncate">{entry.label}</span>
                      </span>
                      <span className="flex items-center gap-2 flex-shrink-0">
                        {entry.href && (
                          <span className="hidden sm:inline font-mono text-[11px] text-[var(--text-secondary)]">
                            {entry.href}
                          </span>
                        )}
                        {isActive && (
                          <ArrowRightOutlined className="text-xs text-[#235c52] dark:text-[#34d399]" />
                        )}
                      </span>
                    </button>
                  );
                })}
              </div>
            ))
          )}
        </div>

        {/* Footer Hints */}
        <div className="px-3.5 py-2 border-t border-[var(--border-subtle)] bg-[var(--surface-muted)] flex items-center justify-between text-[11px] text-[var(--text-secondary)]">
          <div className="flex items-center gap-3">
            <span className="inline-flex items-center gap-1">
              <kbd className="px-1.5 py-0.5 rounded border border-[var(--border-subtle)] bg-[var(--surface-card)] font-mono text-[10px]">
                ↑↓
              </kbd>
              <span>{locale === "vi" ? "Di chuyển" : "Navigate"}</span>
            </span>
            <span className="inline-flex items-center gap-1">
              <kbd className="px-1.5 py-0.5 rounded border border-[var(--border-subtle)] bg-[var(--surface-card)] font-mono text-[10px]">
                ↵
              </kbd>
              <span>{locale === "vi" ? "Mở" : "Open"}</span>
            </span>
          </div>
          <span>
            <kbd className="px-1.5 py-0.5 rounded border border-[var(--border-subtle)] bg-[var(--surface-card)] font-mono text-[10px]">
              ⌘K
            </kbd>
          </span>
        </div>
      </div>
    </Modal>
  );
}
