"use client";

import { useEffect, useMemo, useState } from "react";
import { MediaImage } from "@/components/common/MediaImage";
import { IMAGE_TYPES, MAX_MEDIA_SIZE } from "@/libs/imageUpload";
import {
  App,
  Button,
  Input,
  Modal,
  Popconfirm,
  Segmented,
  Select,
  Skeleton,
  Space,
  Tooltip,
  type TableColumnsType,
} from "antd";
import {
  AppstoreOutlined,
  CopyOutlined,
  DeleteOutlined,
  EyeOutlined,
  FilePdfOutlined,
  InboxOutlined,
  PictureOutlined,
  PlusOutlined,
  ReloadOutlined,
  UnorderedListOutlined,
} from "@ant-design/icons";
import { CursorPagination } from "@/components/admin/CursorPagination";
import {
  AdminDataSurface,
  AdminEmptyState,
  AdminFilterBar,
  AdminFormDrawer,
  AdminPageHeader,
  AdminStatusBadge,
  type AdminFilterChip,
} from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import { getApiErrorMessage } from "@/libs/api";
import {
  useDeleteMedia,
  useMediaFiles,
  useUploadMedia,
  type MediaFileListItem,
} from "@/services/mediaService";
import { ACTION_BITS, hasPermission } from "../_layout/permissions";
import { useCurrentAdminAccess } from "../_layout/useAdminAccess";

type ViewMode = "grid" | "list";
type MediaTypeGroup = "all" | "image" | "other";

const PAGE_SIZE = 24;
const ACCEPTED_TYPES = [
  ...IMAGE_TYPES,
  "application/pdf",
];

function formatBytes(bytes: number) {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

function formatDate(value: string | undefined, locale: "vi" | "en") {
  if (!value) return "—";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "—";
  return date.toLocaleDateString(locale === "vi" ? "vi-VN" : "en-US");
}

function formatMimeLabel(mimeType: string) {
  const labels: Record<string, string> = {
    "image/jpeg": "JPG",
    "image/png": "PNG",
    "image/webp": "WebP",
    "image/gif": "GIF",
    "application/pdf": "PDF",
  };
  return (
    labels[mimeType] ??
    (mimeType.split("/")[1]?.toUpperCase() || mimeType)
  );
}

export default function AdminMediaPage() {
  const { message } = App.useApp();
  const { locale, dict } = useLanguage();
  const isVi = locale === "vi";
  const access = useCurrentAdminAccess();

  const canCreate = hasPermission(access, "media", ACTION_BITS.create);
  const canDelete = hasPermission(access, "media", ACTION_BITS.delete);

  const [before, setBefore] = useState<string>();
  const [after, setAfter] = useState<string>();
  const [history, setHistory] = useState<string[]>([]);
  const [searchInput, setSearchInput] = useState("");
  const [search, setSearch] = useState("");
  const [typeGroup, setTypeGroup] = useState<MediaTypeGroup>("all");
  const [mimeType, setMimeType] = useState<string>();
  const [viewMode, setViewMode] = useState<ViewMode>("grid");

  const [drawerOpen, setDrawerOpen] = useState(false);
  const [dragActive, setDragActive] = useState(false);
  const [file, setFile] = useState<File | null>(null);
  const [altText, setAltText] = useState("");
  const [caption, setCaption] = useState("");
  const [previewUrl, setPreviewUrl] = useState<string | null>(null);
  const [previewItem, setPreviewItem] = useState<MediaFileListItem | null>(
    null,
  );

  useEffect(() => {
    const trimmed = searchInput.trim();
    if (trimmed === search) return;
    const timer = setTimeout(() => {
      setSearch(trimmed);
      setBefore(undefined);
      setAfter(undefined);
      setHistory([]);
    }, 300);
    return () => clearTimeout(timer);
  }, [searchInput, search]);

  useEffect(() => {
    if (!previewUrl) return;
    return () => URL.revokeObjectURL(previewUrl);
  }, [previewUrl]);

  const query = useMediaFiles({
    before,
    after,
    limit: PAGE_SIZE,
    search: search || undefined,
    mimeType,
  });
  const { trigger: upload, isMutating: uploading } = useUploadMedia();
  const { trigger: deleteMedia, isMutating: deleting } = useDeleteMedia();

  const rawFiles = useMemo(() => query.data?.files ?? [], [query.data?.files]);
  const files = useMemo(() => {
    if (typeGroup === "image") {
      return rawFiles.filter((item) => item.mimeType.startsWith("image/"));
    }
    if (typeGroup === "other") {
      return rawFiles.filter((item) => !item.mimeType.startsWith("image/"));
    }
    return rawFiles;
  }, [rawFiles, typeGroup]);

  const resetPagination = () => {
    setBefore(undefined);
    setAfter(undefined);
    setHistory([]);
  };

  const resetFilters = () => {
    setSearchInput("");
    setSearch("");
    setTypeGroup("all");
    setMimeType(undefined);
    resetPagination();
  };

  const closeUploadDrawer = () => {
    setDrawerOpen(false);
    setDragActive(false);
    setFile(null);
    setPreviewUrl(null);
    setAltText("");
    setCaption("");
  };

  const handleSelectFile = (nextFile: File | null) => {
    if (!nextFile) {
      setFile(null);
      setPreviewUrl(null);
      return;
    }
    if (
      !ACCEPTED_TYPES.includes(nextFile.type) ||
      nextFile.size > MAX_MEDIA_SIZE
    ) {
      message.error(
        isVi
          ? "Chỉ hỗ trợ JPG, PNG, WebP, GIF, PDF tối đa 10 MB."
          : "Only JPG, PNG, WebP, GIF, and PDF up to 10 MB are supported.",
      );
      return;
    }
    setFile(nextFile);
    setPreviewUrl(
      nextFile.type.startsWith("image/") ? URL.createObjectURL(nextFile) : null,
    );
  };

  const handleUpload = async () => {
    if (!canCreate) return;
    if (!file) {
      message.warning(dict.adminMedia.fileRequired);
      return;
    }

    try {
      await upload({
        file,
        altText: altText.trim() || undefined,
        caption: caption.trim() || undefined,
      });
      message.success(dict.adminMedia.uploadSuccess);
      closeUploadDrawer();
      resetPagination();
      await query.mutate();
    } catch (error) {
      message.error(
        getApiErrorMessage(error, dict.adminMedia.uploadFailed),
      );
    }
  };

  const handleDelete = async (id: number) => {
    if (!canDelete) return;
    try {
      await deleteMedia(id);
      message.success(dict.adminMedia.deleteSuccess);
      if (previewItem?.id === id) {
        setPreviewItem(null);
      }
      await query.mutate();
    } catch (error) {
      message.error(getApiErrorMessage(error, dict.common.errorOccurred));
    }
  };

  const handleCopyUrl = async (url: string) => {
    try {
      await navigator.clipboard.writeText(url);
      message.success(dict.adminMedia.urlCopied);
    } catch {
      message.error(
        isVi
          ? "Không thể sao chép URL. Vui lòng kiểm tra quyền clipboard."
          : "Unable to copy URL. Please check clipboard permissions.",
      );
    }
  };

  const handleNext = () => {
    const cursor = query.data?.after;
    if (!cursor) return;
    setHistory((current) => [...current, cursor]);
    setBefore(undefined);
    setAfter(cursor);
  };

  const handlePrevious = () => {
    const nextHistory = history.slice(0, -1);
    const cursor = nextHistory.at(-1);
    setHistory(nextHistory);
    setBefore(undefined);
    setAfter(cursor);
  };

  const activeFilterChips = useMemo<AdminFilterChip[]>(() => {
    const chips: AdminFilterChip[] = [];

    if (search) {
      chips.push({
        key: "search",
        label: `${dict.common.search}: ${search}`,
        onRemove: () => {
          setSearchInput("");
          setSearch("");
          resetPagination();
        },
      });
    }

    if (typeGroup !== "all") {
      chips.push({
        key: "typeGroup",
        label:
          typeGroup === "image"
            ? dict.adminMedia.filterTypeImage
            : dict.adminMedia.filterTypeOther,
        onRemove: () => setTypeGroup("all"),
      });
    }

    if (mimeType) {
      chips.push({
        key: "mimeType",
        label: `${dict.adminMedia.mimeType}: ${formatMimeLabel(mimeType)}`,
        onRemove: () => {
          setMimeType(undefined);
          resetPagination();
        },
      });
    }

    return chips;
  }, [dict, mimeType, search, typeGroup]);

  const itemUnit = isVi ? "tệp" : "files";
  const hasActiveFilters = activeFilterChips.length > 0;

  const emptyStateNode = (
    <AdminEmptyState
      icon={<PictureOutlined />}
      title={hasActiveFilters ? dict.admin.noResults : dict.adminMedia.emptyTitle}
      description={dict.adminMedia.emptyDesc}
      action={
        hasActiveFilters ? (
          <Button
            onClick={resetFilters}
            className="!min-h-[40px] sm:!h-9 !rounded-lg text-xs font-medium"
          >
            {dict.admin.resetFilters}
          </Button>
        ) : canCreate ? (
          <Button
            type="primary"
            icon={<PlusOutlined className="text-xs" />}
            onClick={() => setDrawerOpen(true)}
            className="!min-h-[44px] sm:!min-h-[36px] sm:!h-9 !rounded-lg !border-0 !bg-[#235c52] hover:!bg-[#1b4941] dark:!bg-[#2a6f63] dark:hover:!bg-[#358376] text-xs font-semibold text-white"
          >
            {dict.adminMedia.uploadBtn}
          </Button>
        ) : undefined
      }
    />
  );

  const paginationProps = {
    hasPrev: history.length > 0,
    hasNext: Boolean(query.data?.after),
    onPrev: handlePrevious,
    onNext: handleNext,
    count: files.length,
    currentPage: history.length + 1,
    itemName: itemUnit,
    isLoading: query.isValidating,
  };

  const columns: TableColumnsType<MediaFileListItem> = [
    {
      title: dict.adminMedia.title,
      key: "file",
      render: (_value, item) => {
        const isImage = item.mimeType.startsWith("image/");
        const missingAlt = isImage && !item.altText?.trim();
        const displayName = item.originalFileName || item.fileName;
        return (
          <div className="flex items-center gap-3 min-w-0">
            <button
              type="button"
              onClick={() => setPreviewItem(item)}
              aria-label={`${dict.adminMedia.preview}: ${displayName}`}
              className="relative h-10 w-14 shrink-0 overflow-hidden rounded-lg border border-[var(--border-subtle)] bg-[var(--surface-muted)] flex items-center justify-center cursor-pointer focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
            >
              {isImage ? (
                <MediaImage
                  fill
                  sizes="56px"
                  src={item.url}
                  alt={item.altText || displayName}
                  className="object-cover"
                />
              ) : (
                <FilePdfOutlined className="text-lg text-rose-500" />
              )}
            </button>
            <div className="min-w-0 space-y-1">
              <div
                className="truncate text-[13px] font-semibold text-[var(--foreground)] max-w-xs"
                title={displayName}
              >
                {displayName}
              </div>
              <div className="flex flex-wrap items-center gap-1.5">
                {missingAlt && (
                  <AdminStatusBadge
                    tone="warning"
                    label={dict.adminMedia.missingAltBadge}
                  />
                )}
                {item.altText ? (
                  <span className="truncate text-[11px] text-[var(--text-secondary)] max-w-[220px]">
                    {item.altText}
                  </span>
                ) : null}
              </div>
            </div>
          </div>
        );
      },
    },
    {
      title: dict.adminMedia.mimeType,
      dataIndex: "mimeType",
      key: "mimeType",
      width: 110,
      render: (value: string) => (
        <AdminStatusBadge tone="neutral" label={formatMimeLabel(value)} />
      ),
    },
    {
      title: dict.adminMedia.fileSize,
      dataIndex: "fileSize",
      key: "fileSize",
      width: 110,
      render: (size: number) => (
        <span className="font-mono text-xs text-[var(--text-secondary)] tabular-nums">
          {formatBytes(size)}
        </span>
      ),
    },
    {
      title: dict.adminMedia.uploadedAt,
      dataIndex: "createdAt",
      key: "createdAt",
      width: 120,
      render: (value: string) => (
        <span className="font-mono text-xs text-[var(--text-secondary)] tabular-nums">
          {formatDate(value, locale)}
        </span>
      ),
    },
    {
      title: dict.common.actions,
      key: "actions",
      width: 130,
      align: "right",
      render: (_value, item) => (
        <Space size={4}>
          <Tooltip title={dict.adminMedia.copyUrl}>
            <Button
              type="text"
              size="small"
              icon={<CopyOutlined className="text-xs" />}
              onClick={() => void handleCopyUrl(item.url)}
              aria-label={dict.adminMedia.copyUrl}
              className="!min-w-[36px] !min-h-[36px] !w-9 !h-9 rounded-lg text-[var(--text-secondary)] hover:!text-[#235c52] dark:hover:!text-[#34d399] hover:!bg-[var(--primary-light)]"
            />
          </Tooltip>
          <Tooltip title={dict.adminMedia.preview}>
            <Button
              type="text"
              size="small"
              icon={<EyeOutlined className="text-xs" />}
              onClick={() => setPreviewItem(item)}
              aria-label={dict.adminMedia.preview}
              className="!min-w-[36px] !min-h-[36px] !w-9 !h-9 rounded-lg text-[var(--text-secondary)] hover:!text-[#235c52] dark:hover:!text-[#34d399] hover:!bg-[var(--primary-light)]"
            />
          </Tooltip>
          {canDelete && (
            <Popconfirm
              title={dict.adminMedia.deleteConfirmTitle}
              description={dict.adminMedia.deleteConfirmDesc}
              onConfirm={() => void handleDelete(item.id)}
              okText={dict.common.delete}
              cancelText={dict.common.cancel}
              okButtonProps={{ danger: true }}
            >
              <Tooltip title={dict.common.delete}>
                <Button
                  type="text"
                  size="small"
                  danger
                  loading={deleting}
                  icon={<DeleteOutlined className="text-xs" />}
                  aria-label={dict.common.delete}
                  className="!min-w-[36px] !min-h-[36px] !w-9 !h-9 rounded-lg hover:!bg-rose-50 dark:hover:!bg-rose-950/30"
                />
              </Tooltip>
            </Popconfirm>
          )}
        </Space>
      ),
    },
  ];

  return (
    <div className="w-full min-w-0 max-w-full space-y-4">
      <AdminPageHeader
        title={dict.adminMedia.title}
        subtitle={dict.adminMedia.subtitle}
        count={query.data?.totalCount ?? files.length}
        countLabel={itemUnit}
        actions={
          <>
            <Button
              icon={<ReloadOutlined className="text-xs" />}
              onClick={() => void query.mutate()}
              loading={query.isValidating}
              className="!min-h-[44px] sm:!min-h-[36px] sm:!h-9 !rounded-lg !border-[var(--border-subtle)] !bg-[var(--surface-card)] hover:!bg-[var(--surface-muted)] text-xs font-medium !text-[var(--foreground)]"
            >
              {dict.admin.refresh}
            </Button>
            {canCreate && (
              <Button
                type="primary"
                icon={<PlusOutlined className="text-xs" />}
                onClick={() => setDrawerOpen(true)}
                className="!min-h-[44px] sm:!min-h-[36px] sm:!h-9 !rounded-lg !border-0 !bg-[#235c52] hover:!bg-[#1b4941] dark:!bg-[#2a6f63] dark:hover:!bg-[#358376] text-xs font-semibold text-white"
              >
                {dict.adminMedia.uploadBtn}
              </Button>
            )}
          </>
        }
      />

      <AdminFilterBar
        search={{
          value: searchInput,
          onChange: setSearchInput,
          placeholder: dict.adminMedia.searchPlaceholder,
        }}
        filters={
          <>
            <div className="max-w-full overflow-x-auto pb-0.5">
              <Segmented<MediaTypeGroup>
                value={typeGroup}
                onChange={(val) => {
                  setTypeGroup(val);
                  if (val === "other" && mimeType?.startsWith("image/")) {
                    setMimeType(undefined);
                  } else if (val === "image" && mimeType === "application/pdf") {
                    setMimeType(undefined);
                  }
                }}
                options={[
                  { value: "all", label: dict.adminMedia.filterTypeAll },
                  { value: "image", label: dict.adminMedia.filterTypeImage },
                  { value: "other", label: dict.adminMedia.filterTypeOther },
                ]}
                className="admin-segmented-scroll text-xs"
              />
            </div>
            <Select<string | undefined>
              className="w-full sm:w-36 !h-9 text-xs"
              value={mimeType}
              allowClear
              placeholder={dict.adminMedia.mimeType}
              onChange={(value) => {
                setMimeType(value);
                if (value?.startsWith("image/")) setTypeGroup("image");
                else if (value) setTypeGroup("other");
                resetPagination();
              }}
              options={[
                { value: "image/jpeg", label: "JPG" },
                { value: "image/png", label: "PNG" },
                { value: "image/webp", label: "WebP" },
                { value: "image/gif", label: "GIF" },
                { value: "application/pdf", label: "PDF" },
              ]}
            />
            <div className="max-w-full overflow-x-auto pb-0.5">
              <Segmented<ViewMode>
                value={viewMode}
                onChange={setViewMode}
                options={[
                  {
                    value: "grid",
                    icon: <AppstoreOutlined />,
                    label: dict.adminMedia.viewGrid,
                  },
                  {
                    value: "list",
                    icon: <UnorderedListOutlined />,
                    label: dict.adminMedia.viewList,
                  },
                ]}
                className="admin-segmented-scroll text-xs"
              />
            </div>
          </>
        }
        activeFilterChips={activeFilterChips}
        onReset={resetFilters}
        totalText={dict.admin.recordsCount.replace(
          "{count}",
          String(files.length),
        )}
      />

      {viewMode === "list" ? (
        <AdminDataSurface<MediaFileListItem>
          loading={query.isLoading}
          skeletonRows={6}
          dataSource={files}
          columns={columns}
          rowKey="id"
          mobileEmpty={emptyStateNode}
          tableLocale={{ emptyText: emptyStateNode }}
          pagination={paginationProps}
          renderMobileCard={(item) => {
            const isImage = item.mimeType.startsWith("image/");
            const missingAlt = isImage && !item.altText?.trim();
            const displayName = item.originalFileName || item.fileName;
            return (
              <div className="space-y-2.5">
                <div className="flex items-start gap-3">
                  <button
                    type="button"
                    onClick={() => setPreviewItem(item)}
                    aria-label={`${dict.adminMedia.preview}: ${displayName}`}
                    className="relative h-14 w-20 shrink-0 overflow-hidden rounded-lg border border-[var(--border-subtle)] bg-[var(--surface-muted)] flex items-center justify-center cursor-pointer focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                  >
                    {isImage ? (
                      <MediaImage
                        fill
                        sizes="80px"
                        src={item.url}
                        alt={item.altText || displayName}
                        className="object-cover"
                      />
                    ) : (
                      <FilePdfOutlined className="text-2xl text-rose-500" />
                    )}
                  </button>
                  <div className="min-w-0 flex-1 space-y-1">
                    <div
                      className="truncate text-sm font-semibold text-[var(--foreground)]"
                      title={displayName}
                    >
                      {displayName}
                    </div>
                    <div className="text-[11px] font-mono text-[var(--text-secondary)] tabular-nums">
                      {formatBytes(item.fileSize)} ·{" "}
                      {formatDate(item.createdAt, locale)}
                    </div>
                    <div className="flex flex-wrap items-center gap-1.5">
                      <AdminStatusBadge
                        tone="neutral"
                        label={formatMimeLabel(item.mimeType)}
                      />
                      {missingAlt && (
                        <AdminStatusBadge
                          tone="warning"
                          label={dict.adminMedia.missingAltBadge}
                        />
                      )}
                    </div>
                  </div>
                </div>

                <div className="flex flex-wrap items-center gap-2 pt-2 border-t border-[var(--border-subtle)]">
                  <Button
                    size="small"
                    icon={<CopyOutlined className="text-xs" />}
                    onClick={() => void handleCopyUrl(item.url)}
                    className="!min-h-[44px] px-3 !rounded-lg !border-[var(--border-subtle)] !bg-[var(--surface-card)] !text-[var(--foreground)] text-xs font-medium"
                  >
                    {dict.adminMedia.copyUrl}
                  </Button>
                  <Button
                    size="small"
                    icon={<EyeOutlined className="text-xs" />}
                    onClick={() => setPreviewItem(item)}
                    className="!min-h-[44px] px-3 !rounded-lg !border-[var(--border-subtle)] !bg-[var(--surface-card)] !text-[var(--foreground)] text-xs font-medium"
                  >
                    {dict.adminMedia.preview}
                  </Button>
                  {canDelete && (
                    <Popconfirm
                      title={dict.adminMedia.deleteConfirmTitle}
                      description={dict.adminMedia.deleteConfirmDesc}
                      onConfirm={() => void handleDelete(item.id)}
                      okText={dict.common.delete}
                      cancelText={dict.common.cancel}
                      okButtonProps={{ danger: true }}
                    >
                      <Button
                        danger
                        size="small"
                        loading={deleting}
                        icon={<DeleteOutlined className="text-xs" />}
                        className="!min-h-[44px] px-3 !rounded-lg text-xs ml-auto"
                      >
                        {dict.common.delete}
                      </Button>
                    </Popconfirm>
                  )}
                </div>
              </div>
            );
          }}
        />
      ) : query.isLoading ? (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">
          {Array.from({ length: 8 }).map((_, index) => (
            <div
              key={index}
              className="rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-card)] overflow-hidden p-3 space-y-3"
            >
              <Skeleton.Node active className="!aspect-[16/10] !h-auto !w-full" />
              <Skeleton active title={{ width: "70%" }} paragraph={{ rows: 1 }} />
            </div>
          ))}
        </div>
      ) : files.length === 0 ? (
        <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-card)] overflow-hidden">
          {emptyStateNode}
          {(history.length > 0 || Boolean(query.data?.after)) && (
            <CursorPagination {...paginationProps} />
          )}
        </div>
      ) : (
        <div className="space-y-4">
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">
            {files.map((item) => {
              const isImage = item.mimeType.startsWith("image/");
              const missingAlt = isImage && !item.altText?.trim();
              const displayName = item.originalFileName || item.fileName;

              return (
                <article
                  key={item.id}
                  className="flex flex-col overflow-hidden rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-card)]"
                >
                  <button
                    type="button"
                    onClick={() => setPreviewItem(item)}
                    aria-label={`${dict.adminMedia.preview}: ${displayName}`}
                    className="relative aspect-[16/10] w-full flex items-center justify-center bg-[var(--surface-muted)] border-b border-[var(--border-subtle)] overflow-hidden cursor-pointer focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
                  >
                    {isImage ? (
                      <MediaImage
                        fill
                        sizes="(min-width: 640px) 320px, 100vw"
                        src={item.url}
                        alt={item.altText || displayName}
                        className="object-cover"
                      />
                    ) : (
                      <FilePdfOutlined className="text-4xl text-rose-500" />
                    )}
                  </button>

                  <div className="flex-1 space-y-2 p-3.5">
                    <div className="min-w-0">
                      <p
                        className="m-0 truncate text-[13px] font-semibold text-[var(--foreground)]"
                        title={displayName}
                      >
                        {displayName}
                      </p>
                      <p className="m-0 mt-1 text-[11px] font-mono text-[var(--text-secondary)] tabular-nums">
                        {formatBytes(item.fileSize)} ·{" "}
                        {formatDate(item.createdAt, locale)}
                      </p>
                    </div>

                    <div className="flex flex-wrap items-center gap-1.5">
                      <AdminStatusBadge
                        tone="neutral"
                        label={formatMimeLabel(item.mimeType)}
                      />
                      {missingAlt && (
                        <AdminStatusBadge
                          tone="warning"
                          label={dict.adminMedia.missingAltBadge}
                        />
                      )}
                    </div>
                  </div>

                  <div className="flex items-center justify-between gap-1.5 border-t border-[var(--border-subtle)] bg-[var(--surface-muted)] px-3 py-2">
                    <div className="flex items-center gap-1.5">
                      <Tooltip title={dict.adminMedia.copyUrl}>
                        <Button
                          size="small"
                          icon={<CopyOutlined className="text-xs" />}
                          onClick={() => void handleCopyUrl(item.url)}
                          aria-label={dict.adminMedia.copyUrl}
                          className="!min-h-[36px] !rounded-lg !border-[var(--border-subtle)] !bg-[var(--surface-card)] !text-[var(--foreground)] text-xs font-medium"
                        >
                          URL
                        </Button>
                      </Tooltip>
                      <Tooltip title={dict.adminMedia.preview}>
                        <Button
                          size="small"
                          icon={<EyeOutlined className="text-xs" />}
                          onClick={() => setPreviewItem(item)}
                          aria-label={dict.adminMedia.preview}
                          className="!min-w-[36px] !min-h-[36px] !rounded-lg !border-[var(--border-subtle)] !bg-[var(--surface-card)] !text-[var(--foreground)] text-xs"
                        />
                      </Tooltip>
                    </div>

                    {canDelete && (
                      <Popconfirm
                        title={dict.adminMedia.deleteConfirmTitle}
                        description={dict.adminMedia.deleteConfirmDesc}
                        onConfirm={() => void handleDelete(item.id)}
                        okText={dict.common.delete}
                        cancelText={dict.common.cancel}
                        okButtonProps={{ danger: true }}
                      >
                        <Tooltip title={dict.common.delete}>
                          <Button
                            size="small"
                            danger
                            loading={deleting}
                            icon={<DeleteOutlined className="text-xs" />}
                            aria-label={dict.common.delete}
                            className="!min-w-[36px] !min-h-[36px] !rounded-lg"
                          />
                        </Tooltip>
                      </Popconfirm>
                    )}
                  </div>
                </article>
              );
            })}
          </div>

          <div className="rounded-xl border border-[var(--border-subtle)] overflow-hidden bg-[var(--surface-card)]">
            <CursorPagination {...paginationProps} />
          </div>
        </div>
      )}

      {/* Slide-over Upload Drawer */}
      <AdminFormDrawer
        open={drawerOpen && canCreate}
        width={480}
        title={dict.adminMedia.drawerTitle}
        subtitle={dict.adminMedia.dropzoneHint}
        onClose={closeUploadDrawer}
        onSubmit={() => void handleUpload()}
        loading={uploading}
        submitDisabled={!file}
        okText={dict.adminMedia.uploadBtn}
        cancelText={dict.common.cancel}
      >
        <div className="space-y-4">
          <label
            onDragOver={(event) => {
              event.preventDefault();
              setDragActive(true);
            }}
            onDragLeave={() => setDragActive(false)}
            onDrop={(event) => {
              event.preventDefault();
              setDragActive(false);
              const droppedFile = event.dataTransfer.files?.[0] ?? null;
              handleSelectFile(droppedFile);
            }}
            className={`flex cursor-pointer flex-col items-center justify-center rounded-xl border-2 border-dashed p-6 text-center transition-colors focus-within:ring-2 focus-within:ring-[#235c52] dark:focus-within:ring-[#34d399] ${
              dragActive
                ? "border-[#235c52] dark:border-[#34d399] bg-[var(--primary-light)]"
                : "border-[var(--border-subtle)] bg-[var(--surface-muted)] hover:border-[#235c52] dark:hover:border-[#34d399]"
            }`}
          >
            <InboxOutlined className="text-3xl text-[#235c52] dark:text-[#34d399]" />
            <span className="mt-2.5 text-sm font-semibold text-[var(--foreground)]">
              {file?.name ?? dict.adminMedia.dropzoneTitle}
            </span>
            <span className="mt-1 text-xs text-[var(--text-secondary)]">
              {file
                ? `${formatBytes(file.size)} · ${formatMimeLabel(file.type)}`
                : dict.adminMedia.dropzoneHint}
            </span>
            <input
              type="file"
              className="sr-only"
              accept={ACCEPTED_TYPES.join(",")}
              onChange={(event) => {
                handleSelectFile(event.target.files?.[0] ?? null);
                event.target.value = "";
              }}
            />
          </label>

          {file && (
            <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-card)] overflow-hidden">
              {previewUrl ? (
                <div className="relative aspect-[16/10] w-full bg-[var(--surface-muted)] overflow-hidden border-b border-[var(--border-subtle)]">
                  <MediaImage
                    fill
                    src={previewUrl}
                    alt={altText || file.name}
                    className="object-contain"
                  />
                </div>
              ) : (
                <div className="flex items-center gap-3 p-3.5 bg-[var(--surface-muted)]">
                  <FilePdfOutlined className="text-2xl text-rose-500" />
                  <div className="min-w-0 flex-1">
                    <div className="truncate text-xs font-semibold text-[var(--foreground)]">
                      {file.name}
                    </div>
                    <div className="text-[11px] font-mono text-[var(--text-secondary)] tabular-nums">
                      {formatBytes(file.size)}
                    </div>
                  </div>
                </div>
              )}
              <div className="flex items-center justify-between px-3.5 py-2 text-xs text-[var(--text-secondary)] tabular-nums">
                <span className="truncate">{file.name}</span>
                <Button
                  type="text"
                  size="small"
                  danger
                  onClick={() => handleSelectFile(null)}
                  className="!min-h-[36px] text-xs"
                >
                  {dict.common.delete}
                </Button>
              </div>
            </div>
          )}

          <div>
            <label className="block text-xs font-semibold text-[var(--foreground)] mb-1.5">
              {dict.adminMedia.altTextLabel}
            </label>
            <Input
              value={altText}
              onChange={(event) => setAltText(event.target.value)}
              placeholder={dict.adminMedia.altTextPlaceholder}
              maxLength={500}
            />
          </div>

          <div>
            <label className="block text-xs font-semibold text-[var(--foreground)] mb-1.5">
              {dict.adminMedia.captionLabel}
            </label>
            <Input.TextArea
              value={caption}
              onChange={(event) => setCaption(event.target.value)}
              placeholder={dict.adminMedia.captionPlaceholder}
              maxLength={1000}
              rows={3}
            />
          </div>
        </div>
      </AdminFormDrawer>

      {/* Media Preview Modal */}
      <Modal
        rootClassName="admin-dialog"
        open={Boolean(previewItem)}
        title={dict.adminMedia.previewTitle}
        onCancel={() => setPreviewItem(null)}
        footer={
          previewItem ? (
            <div className="flex flex-wrap items-center justify-between gap-2 w-full">
              <Button
                icon={<CopyOutlined className="text-xs" />}
                onClick={() => void handleCopyUrl(previewItem.url)}
                className="!min-h-[36px] !rounded-lg text-xs"
              >
                {dict.adminMedia.copyUrl}
              </Button>
              <Button
                onClick={() => setPreviewItem(null)}
                className="!min-h-[36px] !rounded-lg text-xs"
              >
                {dict.common.close}
              </Button>
            </div>
          ) : null
        }
        width={680}
        destroyOnHidden
      >
        {previewItem && (
          <div className="space-y-4">
            <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-muted)] overflow-hidden flex items-center justify-center min-h-[220px] max-h-[420px]">
              {previewItem.mimeType.startsWith("image/") ? (
                <MediaImage
                  width={680}
                  height={420}
                  src={previewItem.url}
                  alt={
                    previewItem.altText ||
                    previewItem.originalFileName ||
                    previewItem.fileName
                  }
                  className="h-auto max-h-[400px] w-auto max-w-full object-contain"
                />
              ) : (
                <div className="py-10 text-center space-y-2">
                  <FilePdfOutlined className="text-5xl text-rose-500" />
                  <div className="text-xs font-medium text-[var(--text-secondary)]">
                    {previewItem.originalFileName || previewItem.fileName}
                  </div>
                </div>
              )}
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-muted)] p-3 text-xs">
              <div>
                <div className="text-[11px] text-[var(--text-secondary)]">
                  {dict.adminMedia.mimeType}
                </div>
                <div className="mt-0.5 font-semibold text-[var(--foreground)]">
                  {formatMimeLabel(previewItem.mimeType)}
                </div>
              </div>
              <div>
                <div className="text-[11px] text-[var(--text-secondary)]">
                  {dict.adminMedia.fileSize}
                </div>
                <div className="mt-0.5 font-mono font-semibold text-[var(--foreground)] tabular-nums">
                  {formatBytes(previewItem.fileSize)}
                </div>
              </div>
              <div>
                <div className="text-[11px] text-[var(--text-secondary)]">
                  {dict.adminMedia.uploadedAt}
                </div>
                <div className="mt-0.5 font-mono font-semibold text-[var(--foreground)] tabular-nums">
                  {formatDate(previewItem.createdAt, locale)}
                </div>
              </div>
            </div>

            {previewItem.altText && (
              <div className="text-xs">
                <span className="font-semibold text-[var(--foreground)]">
                  {dict.adminMedia.altTextLabel}:{" "}
                </span>
                <span className="text-[var(--text-secondary)]">
                  {previewItem.altText}
                </span>
              </div>
            )}
            {previewItem.caption && (
              <div className="text-xs">
                <span className="font-semibold text-[var(--foreground)]">
                  {dict.adminMedia.captionLabel}:{" "}
                </span>
                <span className="text-[var(--text-secondary)]">
                  {previewItem.caption}
                </span>
              </div>
            )}
          </div>
        )}
      </Modal>
    </div>
  );
}
