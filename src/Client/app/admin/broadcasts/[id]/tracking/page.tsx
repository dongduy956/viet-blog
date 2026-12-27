"use client";

import { useMemo, useState } from "react";
import { useParams } from "next/navigation";
import {
  Alert,
  Button,
  Card,
  Input,
  Select,
  Table,
  Tabs,
  Tooltip,
  type TableColumnsType,
} from "antd";
import {
  BarChartOutlined,
  EyeOutlined,
  LinkOutlined,
  MessageOutlined,
  SearchOutlined,
  TeamOutlined,
  ThunderboltOutlined,
} from "@ant-design/icons";
import {
  AdminEmptyState,
  AdminMobileList,
  AdminStatusBadge,
  type AdminStatusTone,
} from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import { getApiErrorMessage } from "@/libs/api";
import {
  parseBroadcastJobResult,
  useBroadcastDetail,
} from "@/services/broadcastService";
import {
  percentage,
  summarizeTracking,
  useBroadcastTracking,
  type ActivityDay,
  type TrackedLink,
  type TrackedRecipient,
} from "@/services/broadcastTracking";

import { TrendChart } from "@/components/admin/dashboard/DashboardPrimitives";
import { CampaignHeader, CampaignMetrics } from "@/components/admin/broadcast/CampaignOverview";
import styles from "@/components/admin/broadcast/campaign.module.css";
import { ACTION_BITS, hasPermission } from "../../../_layout/permissions";
import { useCurrentAdminAccess } from "../../../_layout/useAdminAccess";

type Person = {
  position: number;
  address: string;
  displayName?: string;
  state: TrackedRecipient["status"] | "queueFailed" | "pending";
  row?: TrackedRecipient;
};

const MOBILE_PAGE_SIZE = 10;

export default function BroadcastTrackingPage() {
  const { id } = useParams<{ id: string }>();
  const {
    dict: { broadcastTracking: t },
    locale,
  } = useLanguage();
  const english = locale === "en";
  const detail = useBroadcastDetail(id, {
    refreshInterval: (data) =>
      ["Pending", "Processing"].includes(data?.broadcast.status ?? "")
        ? 5000
        : 0,
  });
  const report = useBroadcastTracking(detail.data?.broadcast.id);
  const [search, setSearch] = useState("");
  const [filter, setFilter] = useState("all");
  const [mobilePeoplePage, setMobilePeoplePage] = useState(1);
  const [activeTab, setActiveTab] = useState("people");

  const job = detail.data?.broadcast;
  const error = detail.error ?? report.error;
  const refresh = () => {
    void detail.mutate();
    void report.mutate();
  };

  const access = useCurrentAdminAccess();
  const header = (
    <CampaignHeader
      id={id}
      job={job}
      tracking
      refresh={refresh}
      busy={detail.isValidating || report.isValidating}
      canCreate={hasPermission(access, "notifications", ACTION_BITS.update)}
    />
  );

  const rows = useMemo(() => report.data?.recipients ?? [], [report.data?.recipients]);
  const links = useMemo(() => report.data?.links ?? [], [report.data?.links]);
  const days = useMemo(() => report.data?.days ?? [], [report.data?.days]);

  if (error) {
    return (
      <div className="space-y-4">
        {header}
        <Alert
          type="error"
          showIcon
          title={t.error}
          description={getApiErrorMessage(error)}
        />
      </div>
    );
  }

  if (!job || !detail.data || (report.isLoading && !report.data)) {
    return (
      <div className="space-y-4">
        {header}
        <Card
          loading
          className="rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-card)]"
        />
      </div>
    );
  }

  const email = job.channel === "email";
  const peak = days.reduce(
    (max, day) =>
      Math.max(max, day.opens ?? 0, day.clicks ?? 0, day.replies ?? 0),
    1,
  );
  const stats = summarizeTracking(rows);
  const byPosition = new Map(rows.map((row) => [row.position, row]));
  const failures = new Set(
    parseBroadcastJobResult(job.resultJson)?.failures.map((f) => f.address),
  );
  const people: Person[] = detail.data.recipients.map((recipient, index) => {
    const row = byPosition.get(index + 1);
    return {
      ...recipient,
      position: index + 1,
      row,
      state:
        row?.status ??
        (failures.has(recipient.address) ? "queueFailed" : "pending"),
    };
  });
  const date = (value?: string) =>
    value ? new Date(value).toLocaleString(locale) : "—";
  const percent = (value: number | null) =>
    value == null
      ? "—"
      : value.toLocaleString(locale, { maximumFractionDigits: 1 }) + "%";
  const ratio = (count: number, total: number) =>
    percent(percentage(count, total));
  const responseBase = email ? stats.web : stats.sent;
  const matches: Record<string, (person: Person) => boolean> = {
    all: () => true,
    opened: (p) => !!p.row?.opens,
    clicked: (p) => !!p.row?.clicks,
    responded: (p) => !!p.row?.replies,
    quiet: (p) =>
      p.state === "sent" &&
      (!email || !!p.row?.webTracking) &&
      !p.row?.opens &&
      !p.row?.clicks &&
      !p.row?.replies,
    failed: (p) => p.state === "failed" || p.state === "queueFailed",
    pending: (p) => p.state === "pending" || p.state === "sending",
  };
  const query = search.trim().toLowerCase();
  const filtered = people.filter(
    (p) =>
      matches[filter](p) &&
      `${p.address} ${p.displayName ?? ""}`.toLowerCase().includes(query),
  );
  const replies = people
    .filter((p) => p.row?.replies)
    .sort((a, b) =>
      (b.row?.lastReply ?? "").localeCompare(a.row?.lastReply ?? ""),
    );

  const mobilePeopleTotalPages = Math.max(
    1,
    Math.ceil(filtered.length / MOBILE_PAGE_SIZE),
  );
  const safeMobilePeoplePage = Math.min(mobilePeoplePage, mobilePeopleTotalPages);
  const mobilePagedPeople = filtered.slice(
    (safeMobilePeoplePage - 1) * MOBILE_PAGE_SIZE,
    safeMobilePeoplePage * MOBILE_PAGE_SIZE,
  );

  const stateTone = (state: Person["state"]): AdminStatusTone => {
    if (state === "sent") return "success";
    if (state === "failed" || state === "queueFailed") return "danger";
    if (state === "sending") return "info";
    return "neutral";
  };

  const nameColumn: NonNullable<TableColumnsType<Person>>[number] = {
    title: t.audience,
    width: 240,
    ellipsis: true,
    render: (_, p) => (
      <div className="min-w-0">
        {p.displayName && (
          <div className="truncate font-medium text-[var(--foreground)]">
            {p.displayName}
          </div>
        )}
        <div
          className="truncate text-xs text-[var(--text-secondary)]"
          title={p.address}
        >
          {p.address}
        </div>
      </div>
    ),
  };

  const columns: TableColumnsType<Person> = [
    nameColumn,
    {
      title: t.status,
      width: 170,
      render: (_, p) => (
        <Tooltip title={p.row?.sentAt && `${t.sentAt} · ${date(p.row.sentAt)}`}>
          <span className="inline-flex">
            <AdminStatusBadge tone={stateTone(p.state)} label={t[p.state]} />
          </span>
        </Tooltip>
      ),
    },
    ...(["opens", "clicks", "replies"] as const)
      .filter((key) => key !== "opens" || email)
      .map((key) => ({
        title: t[key],
        width: 115,
        sorter: (a: Person, b: Person) => (a.row?.[key] ?? 0) - (b.row?.[key] ?? 0),
        render: (_: unknown, p: Person) => {
          if (p.state !== "sent" || (!p.row?.webTracking && (key !== "replies" || email)))
            return "—";
          const info =
            key === "opens"
              ? t.firstOpen
              : key === "clicks"
                ? t.firstClick
                : t.latestReply;
          const at =
            key === "opens"
              ? p.row?.firstOpen
              : key === "clicks"
                ? p.row?.firstClick
                : p.row?.lastReply;
          return (
            <Tooltip title={at && `${info} · ${date(at)}`}>
              <span className="tabular-nums">{p.row?.[key] ?? 0}</span>
            </Tooltip>
          );
        },
      })),
    {
      title: t.last,
      width: 180,
      render: (_, p) => (
        <span className="tabular-nums text-[var(--text-secondary)]">
          {date(p.row?.lastActivity)}
        </span>
      ),
      sorter: (a, b) =>
        (a.row?.lastActivity ?? "").localeCompare(b.row?.lastActivity ?? ""),
    },
  ];

  const linkColumns: TableColumnsType<TrackedLink> = [
    {
      title: t.link,
      dataIndex: "url",
      render: (url) => <span className="break-all">{url}</span>,
    },
    {
      title: t.audience,
      width: 125,
      dataIndex: "recipients",
      render: (val: number) => <span className="tabular-nums">{val}</span>,
    },
    {
      title: t.visitors,
      width: 130,
      render: (_, row) => (
        <span className="tabular-nums">{row.visitors ?? 0}</span>
      ),
    },
    {
      title: t.clicks,
      width: 120,
      render: (_, row) => (
        <span className="tabular-nums">{row.clicks ?? 0}</span>
      ),
      sorter: (a, b) => (a.clicks ?? 0) - (b.clicks ?? 0),
    },
    {
      title: "CTR",
      width: 100,
      render: (_, row) => (
        <span className="tabular-nums font-medium text-[#235c52] dark:text-[#34d399]">
          {ratio(row.visitors ?? 0, row.recipients)}
        </span>
      ),
    },
  ];

  const metrics = [
    {
      label: t.engaged,
      icon: <ThunderboltOutlined />,
      count: stats.engaged,
      base: responseBase,
      detail: (responseBase - stats.engaged) + " " + t.quiet.toLocaleLowerCase(locale),
      tone: "green",
    },
    {
      label: t.openRate,
      icon: <EyeOutlined />,
      count: stats.opened,
      base: email ? stats.web : 0,
      detail: email ? `${stats.opens} ${t.events}` : t.unmeasured,
      tone: "blue",
    },
    {
      label: t.clickRate,
      icon: <LinkOutlined />,
      count: stats.clicked,
      base: stats.web,
      detail: `${stats.clicks} ${t.events}`,
      tone: "green",
    },
    {
      label: t.replyRate,
      icon: <MessageOutlined />,
      count: stats.responded,
      base: responseBase,
      detail: `${stats.replies} ${t.events}`,
      tone: "amber",
    },
  ] as const;

  const delivery = [
    [t.audience, job.recipientCount],
    [t.queued, job.succeeded],
    [t.queueFailed, job.failed],
    [t.sent, stats.sent],
    [t.failed, stats.failed],
    [t.pending, Math.max(0, job.succeeded - stats.sent - stats.failed)],
  ] as const;

  const trend = days
    .filter(day => Number.isFinite(Date.parse(day.date)))
    .sort((a, b) => Date.parse(a.date) - Date.parse(b.date));
  const showTrend = rows.length > 0 && trend.length >= 4;
  const series = [
    ...(email && stats.web ? [{ key: "opens", label: t.opens, color: "#0284c7" }] : []),
    ...(stats.web ? [{ key: "clicks", label: t.clicks, color: "var(--primary-ink)" }] : []),
    { key: "replies", label: t.replies, color: "#d97706" },
  ];

  return (
    <div className="w-full min-w-0 space-y-4 tabular-nums">
      {header}

      {rows.length > 0 && (
        <CampaignMetrics
          items={metrics.map(m => ({
            label: m.label,
            icon: m.icon,
            tone: m.tone,
            value: ratio(m.count, m.base),
            percent: percentage(m.count, m.base) ?? undefined,
            detail: m.base ? `${m.count}/${m.base} ${t.people} · ${m.detail}` : t.unmeasured,
          }))}
        />
      )}

      <div className={showTrend ? styles.split : undefined}>
        {showTrend && (
          <section className={styles.panel}>
            <h2 className={styles.panelTitle}>
              <BarChartOutlined className="text-primary-ink" />
              {english ? "Daily engagement" : "Tương tác theo ngày"}
            </h2>
            <p className="mt-1 text-xs text-text-secondary">
              {english ? "Only days with recorded activity are shown." : "Chỉ hiển thị những ngày có tương tác."}
            </p>
            <div className="mt-4">
              <TrendChart points={trend} series={series} locale={locale} emptyText={t.empty} />
            </div>
          </section>
        )}
        <section className={styles.panel}>
          <h2 className={styles.panelTitle}>{t.delivery}</h2>
          <dl className={showTrend ? styles.facts : "mt-4 grid grid-cols-2 gap-4 sm:grid-cols-3 xl:grid-cols-6"}>
            {delivery.map(([label, count]) => (
              <div key={label}>
                <dt className="text-[13px] text-text-secondary">{label}</dt>
                <dd className={`font-semibold ${showTrend ? "" : "text-xl"} ${
                  count && (label === t.failed || label === t.queueFailed)
                    ? "text-rose-600 dark:text-rose-400" : ""
                }`}>
                  {count.toLocaleString(locale)}
                </dd>
              </div>
            ))}
          </dl>
          {rows.length > 0 && (
            <div className="mt-3 flex flex-wrap gap-x-6 gap-y-1 border-t border-[var(--border-subtle)] pt-3 text-xs text-[var(--text-secondary)]">
              <span>
                {t.acceptedRate}{" "}
                <b className="text-[var(--foreground)]">
                  {stats.sent <= job.succeeded
                    ? ratio(stats.sent, job.succeeded)
                    : "—"}
                </b>
              </span>
              {(email || stats.web > 0) && (
                <span>
                  {t.coverage}{" "}
                  <b className="text-[var(--foreground)]">
                    {stats.web}/{stats.sent}
                  </b>
                </span>
              )}
            </div>
          )}
        </section>
      </div>

      {!rows.length ? (
        <Alert showIcon type="info" title={t.waiting} />
      ) : (
        <>
          {email && stats.web < stats.sent && (
            <Alert showIcon type="warning" title={t.webHint} />
          )}
          {email && stats.web > 0 && stats.engaged > 0 && stats.opens === 0 && (
            <Alert
              showIcon
              type="info"
              title={t.noOpens}
              description={t.noOpensHint}
            />
          )}
          <div className="space-y-1 rounded-xl bg-(--surface-muted) px-4 py-3">
            <div className="flex flex-wrap items-center gap-x-6 gap-y-2 text-sm text-[var(--text-secondary)]">
              {email && (
                <>
                  <span>
                    {t.ctor}{" "}
                    <b className="text-[var(--foreground)]">
                      {percent(stats.ctor)}
                    </b>
                  </span>
                  <span>
                    {t.rating}{" "}
                    <b className="text-[var(--foreground)]">
                      {stats.averageRating == null
                        ? "—"
                        : stats.averageRating.toFixed(1) + "/5"}
                    </b>
                  </span>
                </>
              )}
              <Tooltip title={t.rates}>
                <span tabIndex={0} className="cursor-help text-xs text-[var(--text-secondary)] underline decoration-dotted">
                  {t.notes}
                </span>
              </Tooltip>
            </div>
            <div className="flex flex-wrap items-center justify-between gap-2">
              <p className="m-0 min-w-0 flex-1 basis-64 text-[13px] leading-relaxed text-text-secondary">
                {email ? t.emailHint : t.telegramHint}
              </p>
              <Button
                icon={<MessageOutlined />}
                className="min-h-10!"
                onClick={() => {
                  setActiveTab("replies");
                  document.getElementById("campaign-activity")?.scrollIntoView({ block: "start" });
                }}
              >
                {t.replies} ({stats.replies})
              </Button>
            </div>
          </div>
        </>
      )}

      <section id="campaign-activity" className="min-w-0 scroll-mt-20 rounded-2xl border border-(--border-subtle) bg-(--surface-card) px-4 pb-4">
        <Tabs className={styles.activity} activeKey={activeTab} onChange={setActiveTab}
          items={[
            {
              key: "people",
              icon: <TeamOutlined />,
              label: `${t.audience} (${people.length})`,
              children: (
                <>
                  <div className="mb-3 flex flex-wrap gap-2">
                    <Input
                      allowClear
                      className="max-w-xs !h-9 !rounded-lg !border-[var(--border-subtle)]"
                      placeholder={t.search}
                      aria-label={t.search}
                      prefix={
                        <SearchOutlined className="text-[var(--text-secondary)]" />
                      }
                      value={search}
                      onChange={(e) => {
                        setSearch(e.target.value);
                        setMobilePeoplePage(1);
                      }}
                    />
                    <Select
                      className="min-w-48 !h-9"
                      value={filter}
                      onChange={(val) => {
                        setFilter(val);
                        setMobilePeoplePage(1);
                      }}
                      aria-label={t.status}
                      options={Object.keys(matches)
                        .filter((key) => email || key !== "opened")
                        .map((key) => ({
                          value: key,
                          label: t[key as keyof typeof t],
                        }))}
                    />
                  </div>

                  <div className="hidden md:block">
                    <Table<Person>
                      size="small"
                      rowKey="position"
                      dataSource={filtered}
                      columns={columns}
                      scroll={{ x: 940 }}
                      pagination={{ pageSize: 10, showSizeChanger: false }}
                      locale={{
                        emptyText: <AdminEmptyState title={t.empty} />,
                      }}
                    />
                  </div>

                  <div className="md:hidden rounded-xl border border-[var(--border-subtle)] overflow-hidden">
                    <AdminMobileList<Person>
                      dataSource={mobilePagedPeople}
                      rowKey="position"
                      emptyState={<AdminEmptyState title={t.empty} />}
                      renderMobileCard={(p) => (
                        <div className="space-y-2">
                          <div className="flex items-start justify-between gap-2">
                            <div className="min-w-0 flex-1">
                              {p.displayName && (
                                <div className="font-semibold text-[13px] text-[var(--foreground)] truncate">
                                  {p.displayName}
                                </div>
                              )}
                              <div className="text-xs text-[var(--text-secondary)] break-all">
                                {p.address}
                              </div>
                            </div>
                            <AdminStatusBadge
                              tone={stateTone(p.state)}
                              label={t[p.state]}
                            />
                          </div>
                          <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-[11px] text-[var(--text-secondary)] tabular-nums">
                            {email && (
                              <span>
                                {t.opens}:{" "}
                                <strong className="text-[var(--foreground)]">
                                  {p.state === "sent" && p.row?.webTracking
                                    ? (p.row?.opens ?? 0)
                                    : "—"}
                                </strong>
                              </span>
                            )}
                            <span>
                              {t.clicks}:{" "}
                              <strong className="text-[var(--foreground)]">
                                {p.state === "sent" && p.row?.webTracking
                                  ? (p.row?.clicks ?? 0)
                                  : "—"}
                              </strong>
                            </span>
                            <span>
                              {t.replies}:{" "}
                              <strong className="text-[var(--foreground)]">
                                {p.state === "sent" &&
                                (p.row?.webTracking || !email)
                                  ? (p.row?.replies ?? 0)
                                  : "—"}
                              </strong>
                            </span>
                          </div>
                          {p.row?.lastActivity && (
                            <div className="text-[11px] text-[var(--text-secondary)] tabular-nums">
                              {t.last}: {date(p.row.lastActivity)}
                            </div>
                          )}
                        </div>
                      )}
                    />
                    {mobilePeopleTotalPages > 1 && (
                      <div className="flex items-center justify-between gap-2 px-3.5 py-2.5 border-t border-[var(--border-subtle)] bg-[var(--surface-muted)] text-xs text-[var(--text-secondary)] tabular-nums">
                        <span>
                          {safeMobilePeoplePage} / {mobilePeopleTotalPages}
                        </span>
                        <div className="flex items-center gap-1.5">
                          <Button
                            size="small"
                            disabled={safeMobilePeoplePage <= 1}
                            onClick={() =>
                              setMobilePeoplePage((p) => Math.max(1, p - 1))
                            }
                            className="!min-h-[36px] !rounded-lg text-xs"
                          >
                            {english ? "Prev" : "Trước"}
                          </Button>
                          <Button
                            size="small"
                            disabled={
                              safeMobilePeoplePage >= mobilePeopleTotalPages
                            }
                            onClick={() =>
                              setMobilePeoplePage((p) =>
                                Math.min(mobilePeopleTotalPages, p + 1),
                              )
                            }
                            className="!min-h-[36px] !rounded-lg text-xs"
                          >
                            {english ? "Next" : "Sau"}
                          </Button>
                        </div>
                      </div>
                    )}
                  </div>
                </>
              ),
            },
            {
              key: "days",
              icon: <BarChartOutlined />,
              label: t.days,
              children: (
                <>
                  <div className="hidden md:block">
                    <Table<ActivityDay>
                      size="small"
                      rowKey="date"
                      dataSource={days}
                      scroll={{ x: 660 }}
                      locale={{
                        emptyText: <AdminEmptyState title={t.empty} />,
                      }}
                      columns={[
                        { title: t.date, width: 210, dataIndex: "date" },
                        ...(["opens", "clicks", "replies"] as const).map(
                          (key) => ({
                            title: t[key],
                            render: (_: unknown, day: ActivityDay) => {
                              if (
                                (key === "opens" && !email) ||
                                (key !== "replies" && !stats.web)
                              )
                                return "—";
                              const count = day[key] ?? 0;
                              const color =
                                key === "opens"
                                  ? "bg-sky-500"
                                  : key === "clicks"
                                    ? "bg-[#235c52] dark:bg-[#34d399]"
                                    : "bg-amber-500";
                              return (
                                <div className="flex items-center gap-2 pr-3">
                                  <span className="w-10 tabular-nums">
                                    {count}
                                  </span>
                                  <div className="h-2 flex-1 overflow-hidden rounded bg-[var(--surface-muted)]">
                                    <div
                                      className={`h-full rounded ${color}`}
                                      style={{ width: `${(100 * count) / peak}%` }}
                                    />
                                  </div>
                                </div>
                              );
                            },
                          }),
                        ),
                      ]}
                    />
                  </div>
                  <div className="md:hidden rounded-xl border border-[var(--border-subtle)] overflow-hidden">
                    <AdminMobileList<ActivityDay>
                      dataSource={days}
                      rowKey="date"
                      emptyState={<AdminEmptyState title={t.empty} />}
                      renderMobileCard={(day) => (
                        <div className="space-y-1.5">
                          <div className="font-semibold text-[13px] text-[var(--foreground)] tabular-nums">
                            {day.date}
                          </div>
                          <div className="flex flex-wrap gap-x-4 gap-y-1 text-xs text-[var(--text-secondary)] tabular-nums">
                            {email && (
                              <span>
                                {t.opens}:{" "}
                                <strong className="text-[var(--foreground)]">
                                  {stats.web ? (day.opens ?? 0) : "—"}
                                </strong>
                              </span>
                            )}
                            <span>
                              {t.clicks}:{" "}
                              <strong className="text-[var(--foreground)]">
                                {stats.web ? (day.clicks ?? 0) : "—"}
                              </strong>
                            </span>
                            <span>
                              {t.replies}:{" "}
                              <strong className="text-[var(--foreground)]">
                                {day.replies ?? 0}
                              </strong>
                            </span>
                          </div>
                        </div>
                      )}
                    />
                  </div>
                </>
              ),
            },
            {
              key: "links",
              icon: <LinkOutlined />,
              label: `${t.links} (${links.length})`,
              children: (
                <>
                  <div className="hidden md:block">
                    <Table<TrackedLink>
                      size="small"
                      rowKey="url"
                      dataSource={links}
                      columns={linkColumns}
                      scroll={{ x: 800 }}
                      locale={{
                        emptyText: <AdminEmptyState title={t.noLinks} />,
                      }}
                    />
                  </div>
                  <div className="md:hidden rounded-xl border border-[var(--border-subtle)] overflow-hidden">
                    <AdminMobileList<TrackedLink>
                      dataSource={links}
                      rowKey="url"
                      emptyState={<AdminEmptyState title={t.noLinks} />}
                      renderMobileCard={(row) => (
                        <div className="space-y-1.5">
                          <div className="text-xs font-medium text-[var(--foreground)] break-all">
                            {row.url}
                          </div>
                          <div className="flex flex-wrap gap-x-3 gap-y-1 text-[11px] text-[var(--text-secondary)] tabular-nums">
                            <span>
                              {t.audience}:{" "}
                              <strong className="text-[var(--foreground)]">
                                {row.recipients}
                              </strong>
                            </span>
                            <span>
                              {t.visitors}:{" "}
                              <strong className="text-[var(--foreground)]">
                                {row.visitors ?? 0}
                              </strong>
                            </span>
                            <span>
                              {t.clicks}:{" "}
                              <strong className="text-[var(--foreground)]">
                                {row.clicks ?? 0}
                              </strong>
                            </span>
                            <span>
                              CTR:{" "}
                              <strong className="text-[#235c52] dark:text-[#34d399]">
                                {ratio(row.visitors ?? 0, row.recipients)}
                              </strong>
                            </span>
                          </div>
                        </div>
                      )}
                    />
                  </div>
                </>
              ),
            },
            {
              key: "replies",
              icon: <MessageOutlined />,
              label: `${t.replies} (${stats.replies})`,
              children: (
                <>
                  {replies.length > 0 && (
                    <p className="mb-3 text-[13px] text-text-secondary">
                      {english
                        ? `${stats.replies} replies from ${replies.length} recipients. Showing the latest reply per person.`
                        : `${stats.replies} phản hồi từ ${replies.length} người. Hiển thị phản hồi mới nhất của mỗi người.`}
                    </p>
                  )}
                  <div className="hidden md:block">
                    <Table<Person>
                      size="small"
                      rowKey="position"
                      dataSource={replies}
                      scroll={{ x: 800 }}
                      locale={{
                        emptyText: <AdminEmptyState title={english ? "No replies yet" : "Chưa có phản hồi"} description={email ? t.emailHint : t.telegramHint} />,
                      }}
                      columns={[
                        nameColumn,
                        {
                          title: t.replies,
                          width: 110,
                          render: (_, p) => (
                            <span className="tabular-nums">
                              {p.row?.replies}
                            </span>
                          ),
                        },
                        {
                          title: t.latestReply,
                          render: (_, p) => (
                            <div className="whitespace-pre-wrap wrap-anywhere flex items-start gap-2">
                              {!!p.row?.rating && (
                                <AdminStatusBadge
                                  tone="warning"
                                  label={`${p.row.rating}/5`}
                                />
                              )}
                              <span>{p.row?.feedback || t.noText}</span>
                            </div>
                          ),
                        },
                        {
                          title: t.replyTime,
                          width: 180,
                          render: (_, p) => (
                            <span className="tabular-nums text-[var(--text-secondary)]">
                              {date(p.row?.lastReply)}
                            </span>
                          ),
                        },
                      ]}
                    />
                  </div>
                  <div className="md:hidden rounded-xl border border-[var(--border-subtle)] overflow-hidden">
                    <AdminMobileList<Person>
                      dataSource={replies}
                      rowKey="position"
                      emptyState={<AdminEmptyState title={english ? "No replies yet" : "Chưa có phản hồi"} description={email ? t.emailHint : t.telegramHint} />}
                      renderMobileCard={(p) => (
                        <div className="space-y-1.5">
                          <div className="flex items-start justify-between gap-2">
                            <div className="min-w-0 flex-1">
                              {p.displayName && (
                                <div className="font-semibold text-[13px] text-[var(--foreground)] truncate">
                                  {p.displayName}
                                </div>
                              )}
                              <div className="text-xs text-[var(--text-secondary)] break-all">
                                {p.address}
                              </div>
                            </div>
                            {!!p.row?.rating && (
                              <AdminStatusBadge
                                tone="warning"
                                label={`${p.row.rating}/5`}
                              />
                            )}
                          </div>
                          <div className="text-xs text-[var(--foreground)] whitespace-pre-wrap break-words">
                            {p.row?.feedback || t.noText}
                          </div>
                          <div className="flex flex-wrap justify-between gap-2 text-[11px] text-[var(--text-secondary)] tabular-nums">
                            <span>
                              {t.replies}: {p.row?.replies ?? 0}
                            </span>
                            <span>{date(p.row?.lastReply)}</span>
                          </div>
                        </div>
                      )}
                    />
                  </div>
                </>
              ),
            },
          ]}
        />
      </section>
    </div>
  );
}
