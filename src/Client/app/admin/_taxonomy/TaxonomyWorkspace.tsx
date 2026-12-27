"use client";

import { AdminSectionFilters } from "@/components/admin/ui/AdminSectionFilters";
import { useEffect, useState } from "react";
import { useSWRConfig } from "swr";
import { Alert, App, Button, Drawer, Select, Tooltip, type TableColumnsType } from "antd";
import {
  DeleteOutlined, EditOutlined, EyeOutlined, PlusOutlined, ReloadOutlined,
} from "@ant-design/icons";
import {
  AdminBulkBar, AdminDataSurface, AdminEmptyState, AdminFilterBar,
  AdminPageHeader, AdminStatusBadge, type AdminFilterChip,
} from "@/components/admin/ui";
import { ImportButton } from "@/components/admin/ImportButton";
import { ContentExportButton } from "@/components/admin/ContentExportButton";
import { useLanguage } from "@/contexts/LanguageContext";
import { useMediaUrls } from "@/hooks/usePublicPostViews";
import { getApiErrorMessage } from "@/libs/api";
import { taxonomyPaths, useTaxonomyCatalog, type TaxonomyRow } from "@/services/taxonomyCatalog";
import type { TaxonomyExportFilters } from "@/services/taxonomyExport";
import type { ExportFormat, ExportJob } from "@/services/exportJobs";
import { ACTION_BITS, hasPermission } from "../_layout/permissions";
import { taxonomyLabel, taxonomySections, type TaxonomyKind } from "../_layout/taxonomy";
import { useCurrentAdminAccess } from "../_layout/useAdminAccess";
import { TaxonomyEditor, type TaxonomyFields } from "./TaxonomyEditor";
import { icons, TaxonomyIcon } from "./TaxonomyIcon";
import styles from "./taxonomy.module.css";

interface Props {
  kind: TaxonomyKind;
  createExport: (filters: TaxonomyExportFilters, format: ExportFormat) => Promise<ExportJob>;
  save: (fields: TaxonomyFields, id?: number) => Promise<unknown>;
  remove: (id: number) => Promise<unknown>;
  removeMany: (ids: number[]) => Promise<{ deletedCount: number }>;
}

type Display = "all" | "active" | "inactive";
type Panel = { type: "view"; item: TaxonomyRow } | { type: "edit"; item?: TaxonomyRow };

export function TaxonomyWorkspace({ kind, createExport, save, remove, removeMany }: Props) {
  const { locale, dict } = useLanguage();
  const { message, modal } = App.useApp();
  const { mutate } = useSWRConfig();
  const access = useCurrentAdminAccess();
  const tabs = taxonomySections(access, locale);
  const canCreate = hasPermission(access, kind, ACTION_BITS.create);
  const canUpdate = hasPermission(access, kind, ACTION_BITS.update);
  const canDelete = hasPermission(access, kind, ACTION_BITS.delete);
  const canBrowseMedia = hasPermission(access, "media", ACTION_BITS.read);
  const vi = locale === "vi";
  const labels = dict.adminTaxonomy;
  const category = kind === "categories";
  const tag = kind === "tags";
  const title = labels[`${kind}Title`];
  const unit = title.toLocaleLowerCase(locale);
  const newLabel = category ? labels.newCategory : tag ? labels.newTag : labels.newSeries;
  const editLabel = category ? labels.editCategory : tag ? labels.editTag : labels.editSeries;
  const detailLabel = vi ? "Xem chi tiết" : "View details";
  const stateLabels = {
    all: vi ? "Tất cả trạng thái" : "All statuses",
    active: vi ? "Hoạt động" : "Active",
    inactive: vi ? "Đã ẩn" : "Hidden",
  };

  const [input, setInput] = useState("");
  const [search, setSearch] = useState("");
  const [display, setDisplay] = useState<Display>("all");
  const [history, setHistory] = useState<string[]>([]);
  const [selected, setSelected] = useState<number[]>([]);
  const [panel, setPanel] = useState<Panel>();
  const [busy, setBusy] = useState(false);

  const filters = {
    search: search || undefined,
    isActive: display === "all" ? undefined : display === "active",
  };
  const { items, next, loading, validating, refresh, error } = useTaxonomyCatalog(
    kind, filters, history.at(-1), tabs.some((tab) => tab.key === kind),
  );
  const covers = useMediaUrls(items.map((item) => item.coverMediaId ?? 0));
  const selectedItems = items.filter((item) => selected.includes(item.id));
  const date = new Intl.DateTimeFormat(vi ? "vi-VN" : "en-GB");
  function created(item: TaxonomyRow) {
    const timestamp = Date.parse(item.createdAt);
    return Number.isFinite(timestamp) ? date.format(timestamp) : "—";
  }

  function resetPage() {
    setHistory([]);
    setSelected([]);
  }

  useEffect(() => {
    const trimmed = input.trim();
    if (trimmed === search) return;
    const timer = setTimeout(() => {
      setSearch(trimmed);
      resetPage();
    }, 300);
    return () => clearTimeout(timer);
  }, [input, search]);

  function clearSearch() {
    setInput("");
    setSearch("");
    resetPage();
  }

  function changeDisplay(value: Display) {
    setDisplay(value);
    resetPage();
  }

  function clearFilters() {
    clearSearch();
    setDisplay("all");
  }

  const chips: AdminFilterChip[] = [];
  if (search) chips.push({ key: "search", label: search, onRemove: clearSearch });
  if (display !== "all") {
    chips.push({ key: "display", label: stateLabels[display], onRemove: () => changeDisplay("all") });
  }

  // Refresh the catalog and any mounted post editor pickers using the same resource.
  async function reloadCatalog() {
    const path = taxonomyPaths[kind];
    await mutate((key) => typeof key === "string" && key.startsWith(path + "?"));
  }

  async function submit(fields: TaxonomyFields) {
    if (busy || panel?.type !== "edit" || !(panel.item ? canUpdate : canCreate)) return;
    setBusy(true);
    try {
      await save(fields, panel.item?.id);
      setPanel(undefined);
      setSelected([]);
      if (!panel.item) clearFilters();
      else if (items.length === 1 && display !== "all" && filters.isActive !== fields.isActive) {
        setHistory((current) => current.slice(0, -1));
      }
      message.success(labels.saveSuccess);
      await reloadCatalog();
    } catch (err) {
      message.error(getApiErrorMessage(err, dict.common.errorOccurred));
    } finally {
      setBusy(false);
    }
  }

  function confirmDelete(row?: TaxonomyRow) {
    if (!canDelete || busy) return;
    const targets = row ? [row] : selectedItems;
    if (!targets.length) return;
    const count = targets.length;
    modal.confirm({
      centered: true,
      title: vi ? `Xóa ${count} ${unit}?` : count === 1 ? "Delete this item?" : `Delete ${count} items?`,
      content: (
        <div className="space-y-2 wrap-anywhere">
          <strong>{targets.slice(0, 3).map((item) => item.name).join(", ")}{count > 3 ? "…" : ""}</strong>
          <p>{labels.deleteConfirmDesc}</p>
        </div>
      ),
      okText: dict.common.delete,
      cancelText: dict.common.cancel,
      okButtonProps: { danger: true },
      focusable: { autoFocusButton: "cancel" },
      async onOk() {
        setBusy(true);
        try {
          let removed = 1;
          if (row) await remove(row.id);
          else removed = Number((await removeMany(targets.map((item) => item.id))).deletedCount);
          message.success(vi ? `Đã xóa ${removed} ${unit}.` : `Deleted ${removed} ${removed === 1 ? "item" : "items"}.`);
          setSelected((ids) => row ? ids.filter((id) => id !== row.id) : []);
          if (removed >= items.length) setHistory((current) => current.slice(0, -1));
          await reloadCatalog();
        } catch (err) {
          message.error(getApiErrorMessage(err, dict.common.errorOccurred));
        } finally {
          setBusy(false);
        }
      },
    });
  }

  function identity(row: TaxonomyRow, full = false) {
    return (
      <div className={styles.identity}>
        <TaxonomyIcon kind={kind} url={covers.data?.[row.coverMediaId ?? 0]} />
        <div className="min-w-0">
          {full ? <strong>{row.name}</strong> : (
            <button
              type="button"
              title={row.name}
              onClick={() => setPanel({ type: "view", item: row })}
              aria-label={`${detailLabel} · ${row.name}`}
            >
              {row.name}
            </button>
          )}
          <div className={styles.meta}>
            <span>#{row.id}</span>
            <span title={row.slug}>{row.slug}</span>
          </div>
        </div>
      </div>
    );
  }

  function badge(row: TaxonomyRow) {
    return <AdminStatusBadge tone={row.isActive ? "success" : "neutral"}
      label={row.isActive ? stateLabels.active : stateLabels.inactive} />;
  }

  function parent(row: TaxonomyRow) {
    return row.parentId
      ? row.parentName || items.find((item) => item.id === row.parentId)?.name || `#${row.parentId}`
      : vi ? "Cấp gốc" : "Top level";
  }

  function hierarchy(row: TaxonomyRow) {
    return (
      <div className={styles.parent}>
        <span title={parent(row)}>{parent(row)}</span>
        <small>{vi ? "Thứ tự" : "Order"} {row.sortOrder ?? 0}</small>
      </div>
    );
  }

  function actions(row: TaxonomyRow) {
    return (
      <div className={styles.actions}>
        <Button
          icon={canUpdate ? <EditOutlined /> : <EyeOutlined />}
          aria-label={`${canUpdate ? dict.common.edit : detailLabel} · ${row.name}`}
          onClick={() => setPanel({ type: canUpdate ? "edit" : "view", item: row })}
          disabled={busy}
        >
          {canUpdate ? (
            <>
              <span className="hidden sm:inline">{dict.common.edit}</span>
              <span className="sm:hidden">{vi ? "Sửa" : "Edit"}</span>
            </>
          ) : vi ? "Chi tiết" : "Details"}
        </Button>
        {canDelete && (
          <Tooltip title={dict.common.delete}>
            <Button danger type="text" aria-label={`${dict.common.delete} ${row.name}`}
              icon={<DeleteOutlined />} disabled={busy} onClick={() => confirmDelete(row)} />
          </Tooltip>
        )}
      </div>
    );
  }

  const columns: TableColumnsType<TaxonomyRow> = [
    { title, key: "name", render: (_, row) => identity(row) },
    {
      title: vi ? "Mô tả" : "Description", key: "description", responsive: ["xl"],
      width: category ? "21%" : "29%",
      render: (_, row) => <span className={styles.description} title={row.description}>{row.description || "—"}</span>,
    },
  ];
  if (category) columns.push({
    title: vi ? "Chuyên mục cha" : "Parent category", key: "parent", width: "17%",
    render: (_, row) => hierarchy(row),
  });
  columns.push(
    {
      title: vi ? "Ngày tạo" : "Created", key: "date", width: 116, responsive: ["lg"],
      render: (_, row) => <span className={styles.date}>{created(row)}</span>,
    },
    { title: dict.adminComments.colStatus, key: "status", width: 132, render: (_, row) => badge(row) },
    { title: dict.adminComments.colActions, key: "actions", align: "right", width: canDelete ? 186 : 144, render: (_, row) => actions(row) },
  );

  const addButton = canCreate && (
    <Button type="primary" icon={<PlusOutlined />} disabled={busy} onClick={() => setPanel({ type: "edit" })}>
      {newLabel}
    </Button>
  );
  const empty = (
    <AdminEmptyState
      icon={icons[kind]}
      title={chips.length ? dict.admin.noResults : vi ? `Chưa có ${unit}` : `No ${unit} yet`}
      description={chips.length ? (vi ? "Thử từ khóa khác hoặc bỏ bộ lọc." : "Try another keyword or clear the filters.") : undefined}
      action={chips.length ? <Button onClick={clearFilters}>{dict.admin.resetFilters}</Button> : addButton}
    />
  );
  const viewed = panel?.type === "view" ? panel.item : undefined;

  return (
    <div className={styles.page}>
      <AdminPageHeader
        title={title}
        subtitle={labels[`${kind}Subtitle`]}
        actions={
          <>
            {canCreate && canUpdate && <ImportButton resourceType={kind} resourceLabel={unit} />}
            <ContentExportButton resourceLabel={unit}
              createExport={(format) => createExport({ ...filters, search: input.trim() || undefined }, format)} />
            <Button aria-label={dict.admin.refresh} icon={<ReloadOutlined />} loading={validating} onClick={() => void refresh()}>
              {dict.admin.refresh}
            </Button>
            {addButton}
          </>
        }
      />

      <AdminSectionFilters
        label={taxonomyLabel(locale)}
        activeKey={kind}
        tabs={tabs.map(tab => ({ ...tab, icon: icons[tab.key] }))}
      >
        <AdminFilterBar
          search={{
            value: input, onChange: setInput,
            placeholder: vi ? "Tìm theo tên, slug hoặc mô tả…" : "Search name, slug or description…",
          }}
          filters={
            <Select<Display>
              value={display}
              onChange={changeDisplay}
              aria-label={dict.adminComments.colStatus}
              className={styles.states}
              options={Object.entries(stateLabels).map(([value, label]) => ({ value, label }))}
            />
          }
          activeFilterChips={chips}
          onReset={clearFilters}
        />
      </AdminSectionFilters>

      {canDelete && (
        <AdminBulkBar
          count={selectedItems.length}
          itemLabel={unit}
          onClear={() => setSelected([])}
          actions={
            <Button danger disabled={busy} icon={<DeleteOutlined />} className="min-h-10!" onClick={() => confirmDelete()}>
              {dict.common.delete}
            </Button>
          }
        />
      )}
      {error && (
        <Alert showIcon type="error" title={dict.common.cannotLoadData}
          description={getApiErrorMessage(error, dict.common.errorOccurred)}
          action={<Button loading={validating} onClick={() => void refresh()}>{dict.common.retry}</Button>} />
      )}
      {(!error || items.length > 0) && (
        <AdminDataSurface<TaxonomyRow>
          loading={loading}
          dataSource={items}
          columns={columns}
          rowKey="id"
          rowSelection={canDelete ? {
            selectedRowKeys: selectedItems.map((item) => item.id),
            onChange: (keys) => setSelected(keys.map(Number)),
            getCheckboxProps: (row) => ({
              disabled: busy, "aria-label": `${vi ? "Chọn" : "Select"} ${row.name}`,
            }),
          } : undefined}
          mobileEmpty={empty}
          tableLocale={{ emptyText: empty }}
          pagination={{
            hasPrev: history.length > 0,
            hasNext: !!next,
            currentPage: history.length + 1,
            isLoading: validating || busy,
            count: items.length,
            itemName: unit,
            onNext: () => {
              if (!next) return;
              setHistory([...history, next]);
              setSelected([]);
            },
            onPrev: () => {
              setHistory(history.slice(0, -1));
              setSelected([]);
            },
          }}
          renderMobileCard={(row) => (
            <div className={styles.mobile}>
              {identity(row)}
              {row.description && <span className={styles.description}>{row.description}</span>}
              <div className="flex items-center justify-between gap-2">
                {category && hierarchy(row)}
                <span className={styles.date}>{created(row)}</span>
              </div>
              <div className={styles.mobileActions}>{badge(row)}{actions(row)}</div>
            </div>
          )}
        />
      )}

      {panel?.type === "edit" && (
        <TaxonomyEditor
          kind={kind}
          item={panel.item}
          title={panel.item ? editLabel : newLabel}
          canBrowseMedia={canBrowseMedia}
          saving={busy}
          onSave={submit}
          onClose={() => setPanel(undefined)}
        />
      )}
      <Drawer
        rootClassName="admin-form-drawer"
        title={vi ? `Chi tiết ${unit}` : detailLabel}
        open={!!viewed}
        size="min(480px, 100vw)"
        onClose={() => setPanel(undefined)}
        footer={viewed && canUpdate && (
          <div className="flex justify-end">
            <Button type="primary" className="min-h-11!" icon={<EditOutlined />}
              onClick={() => setPanel({ type: "edit", item: viewed })}>
              {editLabel}
            </Button>
          </div>
        )}
      >
        {viewed && (
          <div className={styles.full}>
            {identity(viewed, true)}
            <div className="flex flex-wrap justify-between gap-2">
              {badge(viewed)}
              <span className={styles.date}>{vi ? "Ngày tạo" : "Created"} {created(viewed)}</span>
            </div>
            <p>{viewed.description || (vi ? "Chưa có mô tả." : "No description yet.")}</p>
            {category && (
              <div>
                <strong>{vi ? "Chuyên mục cha" : "Parent category"}</strong>
                {hierarchy(viewed)}
              </div>
            )}
          </div>
        )}
      </Drawer>
    </div>
  );
}
