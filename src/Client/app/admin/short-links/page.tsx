"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { Alert, App, Button, Dropdown, Select, Tooltip, type TableColumnsType } from "antd";
import {
  CopyOutlined, DeleteOutlined, EditOutlined, FileTextOutlined, GlobalOutlined, LinkOutlined, LockOutlined,
  MoreOutlined, PlusOutlined, QrcodeOutlined, ReloadOutlined, UserOutlined,
} from "@ant-design/icons";
import { ContentExportButton } from "@/components/admin/ContentExportButton";
import {
  AdminBulkBar, AdminDataSurface, AdminEmptyState, AdminFilterBar, AdminPageHeader, AdminStatusBadge,
  type AdminFilterChip,
} from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import { getApiErrorMessage } from "@/libs/api";
import {
  createShortLinkExport, deleteShortLinks, normalizeShortLinkSearch, updateShortLink, useShortLinks,
  type ShortLink, type ShortLinkFilters,
} from "@/services/shortLinkService";
import { ACTION_BITS, hasPermission } from "../_layout/permissions";
import { useCurrentAdminAccess } from "../_layout/useAdminAccess";
import { ShortLinkEditor } from "./ShortLinkEditor";
import { ShortLinkQr, useCopyShortLink } from "./ShortLinkQr";
import styles from "./shortLinks.module.css";

const TARGET_ICONS = { post: <FileTextOutlined />, author: <UserOutlined />, url: <GlobalOutlined /> };
const STATUS_TONES = { active: "success", disabled: "neutral", expired: "warning" } as const;

type Choices = Pick<ShortLinkFilters, "status" | "targetType" | "hasPassword" | "origin">;

export default function ShortLinksPage() {
  const { message, modal } = App.useApp();
  const { locale, dict, t: translate } = useLanguage();
  const t = dict.adminShortLinks;
  const access = useCurrentAdminAccess();
  const can = (action: keyof typeof ACTION_BITS) => hasPermission(access, "short_links", ACTION_BITS[action]);
  const read = can("read");
  const update = can("update");
  const canDelete = can("delete");
  const copy = useCopyShortLink();

  const [input, setInput] = useState("");
  const [search, setSearch] = useState("");
  const [choices, setChoices] = useState<Choices>({});
  const [sort, setSort] = useState<"newest" | "clicks">("newest");
  const [history, setHistory] = useState<string[]>([]);
  const [selection, setSelection] = useState<number[]>([]);
  const [busy, setBusy] = useState(false);
  const [editing, setEditing] = useState<ShortLink | "new" | null>(null);
  const [shown, setShown] = useState<{ link: ShortLink; title: string } | null>(null);

  function resetPage() {
    setHistory([]);
    setSelection([]);
  }

  useEffect(() => {
    const next = normalizeShortLinkSearch(input);
    if (next === search) return;
    const timer = setTimeout(() => {
      setSearch(next);
      resetPage();
    }, 300);
    return () => clearTimeout(timer);
  }, [input, search]);

  const filters: ShortLinkFilters = { search: search || undefined, ...choices };
  const { links, after, data, error, isLoading, isValidating, mutate } =
    useShortLinks({ ...filters, sort, after: history.at(-1), limit: 20 }, read);
  const selected = links.filter((link) => selection.includes(link.id));
  const number = new Intl.NumberFormat(locale);
  const dates = new Intl.DateTimeFormat(locale === "vi" ? "vi-VN" : "en-GB", { dateStyle: "short", timeStyle: "short" });
  const time = (value: string) => dates.format(new Date(value));

  function choose(change: Choices) {
    setChoices({ ...choices, ...change });
    resetPage();
  }

  function clearSearch() {
    setInput("");
    setSearch("");
    resetPage();
  }

  function resetFilters() {
    setChoices({});
    clearSearch();
  }

  const passwordLabel = choices.hasPassword ? t.withPassword : t.withoutPassword;
  const chips: AdminFilterChip[] = [
    ...(search ? [{ key: "search", label: search, onRemove: clearSearch }] : []),
    ...(choices.status ? [{ key: "status", label: t[choices.status], onRemove: () => choose({ status: undefined }) }] : []),
    ...(choices.targetType ? [{ key: "target", label: t[choices.targetType], onRemove: () => choose({ targetType: undefined }) }] : []),
    ...(choices.hasPassword !== undefined ? [{ key: "password", label: passwordLabel, onRemove: () => choose({ hasPassword: undefined }) }] : []),
    ...(choices.origin ? [{
      key: "origin", label: choices.origin === "admin" ? t.fromAdmin : t.fromShare, onRemove: () => choose({ origin: undefined }),
    }] : []),
  ];

  async function toggle(link: ShortLink) {
    setBusy(true);
    try {
      await updateShortLink(link.id, { isActive: !link.isActive });
      message.success(link.isActive ? t.turnedOff : t.turnedOn);
      await mutate();
    } catch (failure) {
      message.error(getApiErrorMessage(failure, dict.common.errorOccurred));
    } finally {
      setBusy(false);
    }
  }

  function confirmDelete(targets: ShortLink[]) {
    if (!targets.length) return;
    modal.confirm({
      centered: true,
      title: targets.length === 1
        ? translate("adminShortLinks.deleteOne", { code: targets[0].code })
        : translate("adminShortLinks.deleteMany", { count: targets.length }),
      content: t.deleteText,
      okText: dict.common.delete,
      okButtonProps: { danger: true },
      cancelText: dict.common.cancel,
      focusable: { autoFocusButton: "cancel" },
      async onOk() {
        setBusy(true);
        try {
          const count = await deleteShortLinks(targets.map((link) => link.id));
          message.success(translate("adminShortLinks.deleted", { count }));
          setSelection((ids) => ids.filter((id) => !targets.some((link) => link.id === id)));
          if (targets.length >= links.length && history.length) setHistory(history.slice(0, -1));
          else await mutate();
        } catch (failure) {
          message.error(getApiErrorMessage(failure, dict.common.errorOccurred));
        } finally {
          setBusy(false);
        }
      },
    });
  }

  function saved(link: ShortLink) {
    if (editing === "new") {
      setSort("newest");
      resetFilters();
      setShown({ link, title: t.ready });
    } else message.success(t.saved);
    setEditing(null);
    void mutate();
  }

  const identity = (link: ShortLink) => (
    <div className={styles.identity}>
      <div className="min-w-0">
        <div className={styles.code}>
          <Link href={`/admin/short-links/${link.id}`}>/s/{link.code}</Link>
          {link.hasPassword && (
            <Tooltip title={t.withPassword}><LockOutlined role="img" aria-label={t.withPassword} tabIndex={0} /></Tooltip>
          )}
        </div>
        {link.note && <div className={styles.note} title={link.note}>{link.note}</div>}
        {link.isShared && <div className={styles.meta}>{t.fromShare}</div>}
      </div>
      <Tooltip title={t.copy}>
        <Button type="text" icon={<CopyOutlined />} aria-label={`${t.copy} · ${link.code}`} onClick={() => void copy(link)} />
      </Tooltip>
    </div>
  );

  const target = (link: ShortLink) => (
    <div className={styles.target}>
      <span aria-hidden>{TARGET_ICONS[link.targetType]}</span>
      <div className="min-w-0">
        <span className={styles.label} title={link.targetLabel || link.targetUrl}>{link.targetLabel || link.targetUrl || `#${link.targetId}`}</span>
        <span className={styles.meta}>{t[link.targetType]}</span>
        {!link.targetAvailable && <span className={styles.gone}>{t.targetGone}</span>}
      </div>
    </div>
  );

  const state = (link: ShortLink) => (
    <div>
      <AdminStatusBadge tone={STATUS_TONES[link.status]} label={t[link.status]} />
      {link.expiresAt && link.status !== "expired" && (
        <div className={styles.meta}>{translate("adminShortLinks.expires", { time: time(link.expiresAt) })}</div>
      )}
    </div>
  );

  const created = (link: ShortLink, label = "") => (
    <div className={styles.meta}>{label}{time(link.createdAt)}{link.createdByName && <div>{link.createdByName}</div>}</div>
  );

  const actions = (link: ShortLink) => (
    <div className={styles.actions}>
      <Tooltip title={t.qr}>
        <Button icon={<QrcodeOutlined />} aria-label={`${t.qr} · ${link.code}`} onClick={() => setShown({ link, title: t.qr })} />
      </Tooltip>
      {update && (
        <Tooltip title={t.edit}>
          <Button icon={<EditOutlined />} aria-label={`${t.edit} · ${link.code}`} disabled={busy} onClick={() => setEditing(link)} />
        </Tooltip>
      )}
      <Dropdown trigger={["click"]} placement="bottomRight" menu={{
        items: [
          { key: "stats", label: <Link href={`/admin/short-links/${link.id}`}>{t.stats}</Link> },
          ...(link.targetUrl ? [{
            key: "open", label: <a href={link.targetUrl} target="_blank" rel="noopener noreferrer">{t.openTarget}</a>,
          }] : []),
          ...(update ? [{
            key: "toggle", disabled: busy, label: link.isActive ? t.turnOff : t.turnOn, onClick: () => void toggle(link),
          }] : []),
          ...(canDelete ? [{
            key: "delete", danger: true, disabled: busy, label: dict.common.delete, onClick: () => confirmDelete([link]),
          }] : []),
        ],
      }}>
        <Button icon={<MoreOutlined />} aria-label={`${t.more} · ${link.code}`} />
      </Dropdown>
    </div>
  );

  const columns: TableColumnsType<ShortLink> = [
    { title: t.link, key: "link", render: (_, link) => identity(link) },
    { title: t.target, key: "target", render: (_, link) => target(link) },
    { title: dict.common.status, key: "status", width: 150, render: (_, link) => state(link) },
    {
      title: t.opens, key: "opens", width: 96, align: "right",
      render: (_, link) => <strong className="tabular-nums">{number.format(link.clickCount)}</strong>,
    },
    { title: t.created, key: "created", width: 150, responsive: ["xl"], render: (_, link) => created(link) },
    { title: dict.adminComments.colActions, key: "actions", width: 150, align: "right", render: (_, link) => actions(link) },
  ];

  const empty = (
    <AdminEmptyState
      icon={<LinkOutlined />}
      title={chips.length ? dict.admin.noResults : t.empty}
      description={chips.length ? undefined : t.emptyText}
      action={chips.length
        ? <Button onClick={resetFilters}>{dict.admin.resetFilters}</Button>
        : can("create") ? <Button type="primary" icon={<PlusOutlined />} onClick={() => setEditing("new")}>{t.create}</Button> : undefined}
    />
  );

  return (
    <div className={styles.page}>
      <AdminPageHeader
        title={t.title}
        subtitle={t.subtitle}
        actions={
          <>
            {read && (
              <ContentExportButton resourceLabel={t.resource}
                createExport={(format) => createShortLinkExport({ ...choices, search: normalizeShortLinkSearch(input) || undefined }, format)} />
            )}
            <Button icon={<ReloadOutlined />} loading={isValidating} onClick={() => void mutate()}>{dict.admin.refresh}</Button>
            {can("create") && (
              <Button type="primary" icon={<PlusOutlined />} onClick={() => setEditing("new")}>{t.create}</Button>
            )}
          </>
        }
      />
      <AdminFilterBar
        search={{ value: input, onChange: setInput, placeholder: t.searchPlaceholder }}
        filters={
          <>
            <Select<Choices["status"] | "all"> className={styles.filter} aria-label={dict.common.status} value={choices.status ?? "all"}
              onChange={(value) => choose({ status: value === "all" ? undefined : value })}
              options={[
                { value: "all", label: t.allStatuses }, { value: "active", label: t.active },
                { value: "disabled", label: t.disabled }, { value: "expired", label: t.expired },
              ]} />
            <Select<Choices["targetType"] | "all"> className={styles.filter} aria-label={t.target} value={choices.targetType ?? "all"}
              onChange={(value) => choose({ targetType: value === "all" ? undefined : value })}
              options={[
                { value: "all", label: t.allTargets }, { value: "post", label: t.post },
                { value: "author", label: t.author }, { value: "url", label: t.url },
              ]} />
            <Select className={styles.filter} aria-label={t.password}
              value={choices.hasPassword === undefined ? "all" : choices.hasPassword ? "yes" : "no"}
              onChange={(value) => choose({ hasPassword: value === "all" ? undefined : value === "yes" })}
              options={[
                { value: "all", label: t.allPasswords }, { value: "yes", label: t.withPassword }, { value: "no", label: t.withoutPassword },
              ]} />
            <Select<Choices["origin"] | "all"> className={styles.filter} aria-label={t.allOrigins} value={choices.origin ?? "all"}
              onChange={(value) => choose({ origin: value === "all" ? undefined : value })}
              options={[
                { value: "all", label: t.allOrigins }, { value: "admin", label: t.fromAdmin }, { value: "share", label: t.fromShare },
              ]} />
            <Select className={styles.filter} aria-label={t.sort} value={sort}
              onChange={(value) => { setSort(value); resetPage(); }}
              options={[{ value: "newest", label: t.newest }, { value: "clicks", label: t.mostOpened }]} />
          </>
        }
        activeFilterChips={chips}
        onReset={resetFilters}
      />

      {canDelete && (
        <AdminBulkBar count={selected.length} itemLabel={t.unit} onClear={() => setSelection([])}
          actions={
            <Button danger className="min-h-10!" icon={<DeleteOutlined />} disabled={busy} onClick={() => confirmDelete(selected)}>
              {dict.common.delete}
            </Button>
          } />
      )}

      {error && (
        <Alert showIcon type="error" title={dict.common.cannotLoadData}
          description={getApiErrorMessage(error, dict.common.errorOccurred)}
          action={<Button loading={isValidating} onClick={() => void mutate()}>{dict.common.retry}</Button>} />
      )}
      {(!error || data) && (
        <AdminDataSurface<ShortLink>
          dataSource={links}
          columns={columns}
          rowKey="id"
          loading={isLoading}
          rowSelection={canDelete ? {
            selectedRowKeys: selected.map((link) => link.id),
            onChange: (keys) => setSelection(keys.map(Number)),
            getCheckboxProps: (link) => ({
              disabled: busy, "aria-label": translate("adminShortLinks.select", { code: link.code }),
            }),
          } : undefined}
          mobileEmpty={empty}
          tableLocale={{ emptyText: empty }}
          pagination={{
            hasPrev: history.length > 0,
            hasNext: !!after,
            currentPage: history.length + 1,
            isLoading: isValidating || busy,
            count: links.length,
            itemName: t.unit,
            onNext: () => {
              if (!after) return;
              setHistory([...history, after]);
              setSelection([]);
            },
            onPrev: () => {
              setHistory(history.slice(0, -1));
              setSelection([]);
            },
          }}
          renderMobileCard={(link) => (
            <div className={styles.mobile}>
              {identity(link)}
              {target(link)}
              <div className="flex flex-wrap items-start justify-between gap-2">
                {state(link)}
                <span>{t.opens}: <strong className="tabular-nums">{number.format(link.clickCount)}</strong></span>
              </div>
              {created(link, `${t.created} · `)}
              {actions(link)}
            </div>
          )}
        />
      )}

      {editing && <ShortLinkEditor link={editing === "new" ? undefined : editing} onClose={() => setEditing(null)} onSaved={saved} />}
      {shown && <ShortLinkQr {...shown} onClose={() => setShown(null)} />}
    </div>
  );
}
