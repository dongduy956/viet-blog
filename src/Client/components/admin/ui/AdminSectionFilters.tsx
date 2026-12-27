import type { ReactNode } from "react";
import Link from "next/link";
import styles from "./sectionFilters.module.css";

interface Section {
  key: string;
  label: string;
  compactLabel: string;
  href: string;
  icon: ReactNode;
}

export function AdminSectionFilters({ label, tabs, activeKey, children, onBeforeNavigate }: {
  label: string;
  tabs: Section[];
  activeKey: string;
  children?: ReactNode;
  onBeforeNavigate?: (tab: Section) => boolean;
}) {
  return (
    <div className={styles.controls}>
      <nav aria-label={label} className={styles.tabs}>
        {tabs.map((tab) => (
          <Link
            key={tab.key}
            href={tab.href}
            aria-current={activeKey === tab.key ? "page" : undefined}
            onNavigate={onBeforeNavigate ? event => {
              if (!onBeforeNavigate(tab)) event.preventDefault();
            } : undefined}
          >
            {tab.icon}
            <span className="sm:hidden">{tab.compactLabel}</span>
            <span className="hidden sm:inline">{tab.label}</span>
          </Link>
        ))}
      </nav>
      {children}
    </div>
  );
}
