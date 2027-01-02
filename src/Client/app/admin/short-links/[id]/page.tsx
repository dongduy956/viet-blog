"use client";

import { useState } from "react";
import Link from "next/link";
import { useParams } from "next/navigation";
import { Alert, Button, Segmented } from "antd";
import { CopyOutlined, EditOutlined, LinkOutlined, QrcodeOutlined } from "@ant-design/icons";
import { DashboardSection, StatCard, TrendChart } from "@/components/admin/dashboard/DashboardPrimitives";
import { RankedList } from "@/components/admin/dashboard/RankedList";
import { AdminEmptyState, AdminPageHeader } from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import { ApiError, getApiErrorMessage } from "@/libs/api";
import { useSiteSettings } from "@/services/settingsService";
import { useShortLinkStats } from "@/services/shortLinkService";
import { ACTION_BITS, hasPermission } from "../../_layout/permissions";
import { useCurrentAdminAccess } from "../../_layout/useAdminAccess";
import { ShortLinkEditor } from "../ShortLinkEditor";
import { ShortLinkQr, useCopyShortLink } from "../ShortLinkQr";
import styles from "../shortLinks.module.css";

const SOURCE_NAMES: Record<string, string> = {
  facebook: "Facebook", zalo: "Zalo", telegram: "Telegram", instagram: "Instagram", tiktok: "TikTok", youtube: "YouTube",
  x: "X", linkedin: "LinkedIn", google: "Google",
};

export default function ShortLinkStatsPage() {
  const { id } = useParams<{ id: string }>();
  const { locale, dict, t: translate } = useLanguage();
  const t = dict.adminShortLinks;
  const access = useCurrentAdminAccess();
  const copy = useCopyShortLink();
  const { siteName } = useSiteSettings();
  const [days, setDays] = useState(30);
  const [dialog, setDialog] = useState<"edit" | "qr" | null>(null);
  const { stats, error, isLoading, isValidating, mutate } =
    useShortLinkStats(id, days, hasPermission(access, "short_links", ACTION_BITS.read));
  const link = stats?.link;
  const number = (value: number) => value.toLocaleString(locale);
  const label = (kind: "source" | "device", name: string) =>
    name === "site" ? siteName : SOURCE_NAMES[name] ?? (t as Record<string, string>)[`${kind}_${name}`] ?? name;

  if (!stats && !isLoading) {
    const missing = !error || (error instanceof ApiError && error.status === 404);
    return (
      <div className={styles.page}>
        <AdminPageHeader title={t.stats} backHref="/admin/short-links" backLabel={t.back} />
        {missing
          ? <AdminEmptyState icon={<LinkOutlined />} title={t.notFound} description={t.notFoundText}
              action={<Link href="/admin/short-links">{t.back}</Link>} />
          : <Alert showIcon type="error" title={dict.common.cannotLoadData}
              description={getApiErrorMessage(error, dict.common.errorOccurred)}
              action={<Button loading={isValidating} onClick={() => void mutate()}>{dict.common.retry}</Button>} />}
      </div>
    );
  }

  const shares = (kind: "source" | "device", rows: { name: string; clicks: number }[]) => (
    <RankedList emptyText={t.noOpens} items={rows.map((row) => ({
      id: row.name,
      label: label(kind, row.name),
      amount: row.clicks,
      value: `${number(row.clicks)} (${Math.round((row.clicks / (stats?.periodClicks || 1)) * 100)}%)`,
    }))} />
  );
  const dates = new Intl.DateTimeFormat(locale === "vi" ? "vi-VN" : "en-GB", { dateStyle: "medium", timeZone: "UTC" });
  const opened = link?.lastClickedAt && new Intl.DateTimeFormat(locale === "vi" ? "vi-VN" : "en-GB", {
    dateStyle: "short", timeStyle: "short",
  }).format(new Date(link.lastClickedAt));

  return (
    <div className={styles.page}>
      <AdminPageHeader
        title={link ? `/s/${link.code}` : t.stats}
        subtitle={link && [link.note, link.targetLabel || link.targetUrl].filter(Boolean).join(" · ")}
        backHref="/admin/short-links"
        backLabel={t.back}
        actions={link && (
          <>
            <Button icon={<CopyOutlined />} onClick={() => void copy(link)}>{t.copy}</Button>
            <Button icon={<QrcodeOutlined />} onClick={() => setDialog("qr")}>{t.qr}</Button>
            {hasPermission(access, "short_links", ACTION_BITS.update) && (
              <Button icon={<EditOutlined />} onClick={() => setDialog("edit")}>{t.edit}</Button>
            )}
          </>
        )}
      />
      {link && link.status !== "active" && <Alert showIcon type="warning" title={link.status === "expired" ? t.expired : t.disabled} />}
      {link && !link.targetAvailable && <Alert showIcon type="warning" title={t.targetGone} />}
      {error && (
        <Alert showIcon type="error" title={dict.common.cannotLoadData}
          description={getApiErrorMessage(error, dict.common.errorOccurred)}
          action={<Button loading={isValidating} onClick={() => void mutate()}>{dict.common.retry}</Button>} />
      )}

      <Segmented className="justify-self-start" aria-label={t.period} value={days} onChange={setDays}
        options={[7, 30, 90].map((count) => ({ value: count, label: translate("adminShortLinks.days", { count }) }))} />

      <div className={styles.cards} aria-busy={isValidating}>
        <StatCard label={translate("adminShortLinks.periodOpens", { count: stats?.days ?? days })}
          value={stats && number(stats.periodClicks)} note={t.periodHint} />
        <StatCard label={t.totalOpens} value={link && number(link.clickCount)} note={t.totalHint} />
        <StatCard label={t.lastOpened} value={link && (opened || t.never)} note={t.lastHint} />
      </div>

      {stats && (
        <>
          <DashboardSection title={t.daily} description={t.dailyHint}>
            <TrendChart points={stats.activity} locale={locale} emptyText={t.noOpens} dateSuffix="" picker={false}
              series={[{ key: "clicks", label: t.opens, color: "var(--primary-ink)" }]} />
            <details className={styles.table}>
              <summary>{t.asTable}</summary>
              <div>
                <table>
                  <thead><tr><th scope="col">{t.date}</th><th scope="col">{t.opens}</th></tr></thead>
                  <tbody>{[...stats.activity].reverse().map((day) => (
                    <tr key={day.date}><th scope="row">{dates.format(new Date(day.date))}</th><td>{number(day.clicks)}</td></tr>
                  ))}</tbody>
                </table>
              </div>
            </details>
          </DashboardSection>
          <div className={styles.shares}>
            <DashboardSection title={t.sources} description={t.sourcesHint}>{shares("source", stats.sources)}</DashboardSection>
            <DashboardSection title={t.devices} description={t.devicesHint}>{shares("device", stats.devices)}</DashboardSection>
          </div>
        </>
      )}

      {link && dialog === "edit" && (
        <ShortLinkEditor link={link} onClose={() => setDialog(null)} onSaved={() => { setDialog(null); void mutate(); }} />
      )}
      {link && dialog === "qr" && <ShortLinkQr link={link} title={t.qr} onClose={() => setDialog(null)} />}
    </div>
  );
}
