"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import Link from "next/link";
import dayjs from "dayjs";
import {
  Alert,
  App,
  Button,
  DatePicker,
  Popconfirm,
  Select,
  Tag,
  type TableColumnsType,
} from "antd";
import {
  BranchesOutlined,
  DeleteOutlined,
  CheckCircleOutlined,
  EditOutlined,
  FileTextOutlined,
  InboxOutlined,
  ReloadOutlined,
  ScheduleOutlined,
  StarFilled,
  StarOutlined,
} from "@ant-design/icons";
import {
  useAdminPosts,
  useDeleteManyPosts,
  useDeletePost,
} from "@/services/postService";
import { useCategories } from "@/services/categoryService";
import { useTags } from "@/services/tagService";
import { useSeries } from "@/services/seriesService";
import { useListUsers } from "@/services/userService";
import { createPostExport } from "@/services/postExport";
import {
  buildSeriesOptions,
  buildTagOptions,
  resolveSeriesDisplayLabel,
  resolveTagDisplayLabel,
} from "@/services/postFormHelpers";
import { ContentExportButton } from "@/components/admin/ContentExportButton";
import { ImportButton } from "@/components/admin/ImportButton";
import {
  AdminBulkBar,
  AdminDataSurface,
  AdminEmptyState,
  AdminFilterBar,
  AdminPageHeader,
  type AdminFilterChip,
} from "@/components/admin/ui";
import { ACTION_BITS, canManagePost, hasPermission } from "@/app/admin/_layout/permissions";
import { useCurrentAdminAccess } from "@/app/admin/_layout/useAdminAccess";
import { useLanguage } from "@/contexts/LanguageContext";
import { getApiErrorMessage } from "@/libs/api/base";
import type { PostDto } from "@/libs/api";
import { useMediaUrls } from "@/hooks/usePublicPostViews";
import {
  Classification, NewPostLink, PostActions, PostIdentity, PostStatus, PostViews,
} from "./PostListItems";
import styles from "./posts.module.css";

type DateRange = [dayjs.Dayjs | null, dayjs.Dayjs | null] | null;

interface PostFilters {
  debouncedSearch: string;
  selectedStatuses: string[];
  /** Set to the moment of the click when only scheduled posts are wanted. */
  scheduledAfter?: string;
  selectedCategoryIds: number[];
  selectedTagIds: number[];
  selectedSeriesIds: number[];
  selectedAuthorIds: number[];
  isFeatured?: boolean;
  createdDateRange: DateRange;
  publishedDateRange: DateRange;
}

const emptyFilters: PostFilters = {
  debouncedSearch: "",
  selectedStatuses: [],
  selectedCategoryIds: [],
  selectedTagIds: [],
  selectedSeriesIds: [],
  selectedAuthorIds: [],
  isFeatured: undefined,
  createdDateRange: null,
  publishedDateRange: null,
};

export default function AdminPostsPage() {
  const { message } = App.useApp();
  const { locale, dict } = useLanguage();
  const isVi = locale === "vi";
  const access = useCurrentAdminAccess();

  const canCreate = hasPermission(access, "posts", ACTION_BITS.create);
  const canUpdate = hasPermission(access, "posts", ACTION_BITS.update);
  const canDelete = hasPermission(access, "posts", ACTION_BITS.delete);
  const canReadUsers = hasPermission(access, "users", ACTION_BITS.read);

  const [pageHistory, setPageHistory] = useState<string[]>([]);
  const [selectedRowKeys, setSelectedRowKeys] = useState<number[]>([]);
  const [showAdvanced, setShowAdvanced] = useState(false);
  const [search, setSearch] = useState("");
  const [criteria, setCriteria] = useState(emptyFilters);
  const {
    debouncedSearch, selectedStatuses, scheduledAfter, selectedCategoryIds, selectedTagIds,
    selectedSeriesIds, selectedAuthorIds, isFeatured, createdDateRange, publishedDateRange,
  } = criteria;

  // Update filters and clear the old cursor in the same render.
  const applyFilters = useCallback((patch: Partial<PostFilters>) => {
    setCriteria(previous => ({ ...previous, ...patch }));
    setPageHistory([]);
    setSelectedRowKeys([]);
  }, []);

  useEffect(() => {
    const value = search.trim();
    if (value === debouncedSearch) return;
    const timer = setTimeout(() => applyFilters({ debouncedSearch: value }), 300);
    return () => clearTimeout(timer);
  }, [search, debouncedSearch, applyFilters]);

  const createdAtFrom = createdDateRange?.[0]
    ? createdDateRange[0].startOf("day").toISOString()
    : undefined;
  const createdAtTo = createdDateRange?.[1]
    ? createdDateRange[1].endOf("day").toISOString()
    : undefined;
  const publishedFrom = publishedDateRange?.[0]?.startOf("day").toISOString();
  // Both are ISO times, so the later one is the greater text.
  const publishedAtFrom = [publishedFrom, scheduledAfter].filter((value): value is string => !!value).sort().at(-1);
  const publishedAtTo = publishedDateRange?.[1]
    ? publishedDateRange[1].endOf("day").toISOString()
    : undefined;

  const filters = {
    search: debouncedSearch || undefined,
    statuses: selectedStatuses.length > 0 ? selectedStatuses : undefined,
    categoryIds: selectedCategoryIds.length > 0 ? selectedCategoryIds : undefined,
    tagIds: selectedTagIds.length > 0 ? selectedTagIds : undefined,
    seriesIds: selectedSeriesIds.length > 0 ? selectedSeriesIds : undefined,
    isFeatured,
    authorIds: selectedAuthorIds.length > 0 ? selectedAuthorIds : undefined,
    createdAtFrom,
    createdAtTo,
    publishedAtFrom,
    publishedAtTo,
  };
  const { data, error, isLoading, isValidating, mutate } = useAdminPosts({
    ...filters,
    after: pageHistory.at(-1),
    limit: 20,
  });

  const { data: categoriesData } = useCategories(undefined, undefined, 100);
  const { data: tagsData } = useTags(undefined, undefined, 100);
  const { data: seriesData } = useSeries(undefined, undefined, 100);
  const { data: usersData } = useListUsers(
    undefined,
    undefined,
    100,
    canReadUsers,
  );

  const posts = data?.posts ?? [];
  const covers = useMediaUrls(posts.map(post => post.coverMediaId ?? 0));
  const categories = categoriesData?.categories ?? [];
  const tags = tagsData?.tags ?? [];
  const seriesList = seriesData?.series ?? [];
  const authors = usersData?.users ?? [];
  const afterCursor = data?.after ?? undefined;

  const tagOptions = useMemo(
    () => buildTagOptions(tagsData?.tags),
    [tagsData?.tags],
  );
  const tagMap = useMemo(() => {
    const map = new Map<number, string>();
    tagOptions.forEach((opt) => map.set(opt.value, opt.name ?? ""));
    return map;
  }, [tagOptions]);

  const seriesOptions = useMemo(
    () => buildSeriesOptions(seriesData?.series),
    [seriesData?.series],
  );
  const seriesMap = useMemo(() => {
    const map = new Map<number, string>();
    seriesOptions.forEach((opt) => map.set(opt.value, opt.title ?? ""));
    return map;
  }, [seriesOptions]);

  const { trigger: deleteTrigger } = useDeletePost();
  const { trigger: deleteManyTrigger, isMutating: deletingMany } =
    useDeleteManyPosts();

  const handleNext = () => {
    if (!afterCursor) return;
    setPageHistory((prev) => [...prev, afterCursor]);
    setSelectedRowKeys([]);
  };

  const handlePrev = () => {
    setPageHistory(history => history.slice(0, -1));
    setSelectedRowKeys([]);
  };

  const resetFilters = () => {
    setSearch("");
    applyFilters(emptyFilters);
  };

  const activeFilterChips: AdminFilterChip[] = [];

  if (debouncedSearch) {
    activeFilterChips.push({
      key: "search",
      label: `${dict.common.search}: ${debouncedSearch}`,
      onRemove: () => {
        setSearch("");
        applyFilters({ debouncedSearch: "" });
      },
    });
  }

  if (selectedStatuses.length > 0) {
    const statusText = selectedStatuses
      .map((s) => s === "archived" ? (isVi ? "Đã lưu trữ" : "Archived")
        : s !== "published" ? dict.admin.draft
        : scheduledAfter ? (isVi ? "Đã lên lịch" : "Scheduled") : dict.admin.published)
      .join(", ");
    activeFilterChips.push({
      key: "status",
      label: `${dict.adminPosts.colStatus}: ${statusText}`,
      onRemove: () => applyFilters({ selectedStatuses: [], scheduledAfter: undefined }),
    });
  }

  if (selectedCategoryIds.length > 0) {
    const catText = selectedCategoryIds
      .map(
        (id) =>
          categories.find((c) => Number(c.id) === Number(id))?.name ?? id,
      )
      .join(", ");
    activeFilterChips.push({
      key: "category",
      label: `${dict.adminPosts.filterCategory}: ${catText}`,
      onRemove: () => applyFilters({ selectedCategoryIds: [] }),
    });
  }

  if (selectedTagIds.length > 0) {
    const tagText = selectedTagIds
      .map(
        (id) =>
          tagMap.get(Number(id)) ||
          tags.find((t) => Number(t.id) === Number(id))?.name ||
          id,
      )
      .join(", ");
    activeFilterChips.push({
      key: "tags",
      label: `${dict.adminPosts.filterTag}: ${tagText}`,
      onRemove: () => applyFilters({ selectedTagIds: [] }),
    });
  }

  if (selectedSeriesIds.length > 0) {
    const seriesText = selectedSeriesIds
      .map(
        (id) =>
          seriesMap.get(Number(id)) ||
          seriesList.find((s) => Number(s.id) === Number(id))?.title ||
          id,
      )
      .join(", ");
    activeFilterChips.push({
      key: "series",
      label: `${dict.adminPosts.filterSeries}: ${seriesText}`,
      onRemove: () => applyFilters({ selectedSeriesIds: [] }),
    });
  }

  if (isFeatured !== undefined) {
    activeFilterChips.push({
      key: "featured",
      label: `${dict.adminPosts.filterFeatured}: ${
        isFeatured
          ? dict.adminPosts.featuredOnly
          : dict.adminPosts.regularOnly
      }`,
      onRemove: () => applyFilters({ isFeatured: undefined }),
    });
  }

  if (selectedAuthorIds.length > 0) {
    const authorText = selectedAuthorIds
      .map((id) => authors.find((u) => u.id === id)?.displayName ?? id)
      .join(", ");
    activeFilterChips.push({
      key: "authors",
      label: `${dict.adminPosts.filterAuthor}: ${authorText}`,
      onRemove: () => applyFilters({ selectedAuthorIds: [] }),
    });
  }

  if (createdDateRange?.[0] && createdDateRange?.[1]) {
    activeFilterChips.push({
      key: "createdRange",
      label: `${dict.adminPosts.dateCreatedRange}: ${createdDateRange[0].format("DD/MM/YYYY")} - ${createdDateRange[1].format("DD/MM/YYYY")}`,
      onRemove: () => applyFilters({ createdDateRange: null }),
    });
  }

  if (publishedDateRange?.[0] && publishedDateRange?.[1]) {
    activeFilterChips.push({
      key: "publishedRange",
      label: `${dict.adminPosts.datePublishedRange}: ${publishedDateRange[0].format("DD/MM/YYYY")} - ${publishedDateRange[1].format("DD/MM/YYYY")}`,
      onRemove: () => applyFilters({ publishedDateRange: null }),
    });
  }

  const handleDelete = async (id: number) => {
    try {
      await deleteTrigger(id);
      message.success(dict.adminPosts.deleteSuccess);
      setSelectedRowKeys((prev) => prev.filter((k) => k !== id));
      void mutate();
    } catch (err) {
      message.error(getApiErrorMessage(err, dict.common.errorOccurred));
    }
  };

  const handleBatchDelete = async () => {
    if (selectedRowKeys.length === 0) return;
    try {
      const res = await deleteManyTrigger(selectedRowKeys);
      message.success(
        isVi
          ? `Đã chuyển ${res.deletedCount} bài viết vào Thùng rác.`
          : `Moved ${res.deletedCount} articles to the trash.`,
      );
      setSelectedRowKeys([]);
      void mutate();
    } catch (err) {
      message.error(getApiErrorMessage(err, dict.common.errorOccurred));
    }
  };

  const renderActions = (post: PostDto) => (
    <PostActions
      post={post}
      canUpdate={canManagePost(access, post, ACTION_BITS.update)}
      canDelete={canManagePost(access, post, ACTION_BITS.delete)}
      onDelete={handleDelete}
    />
  );

  const renderIdentity = (post: PostDto) => (
    <PostIdentity post={post} cover={covers.data?.[post.coverMediaId ?? 0]} />
  );

  const columns: TableColumnsType<PostDto> = [
    {
      title: dict.adminPosts.colTitle,
      key: "title",
      render: (_, post) => (
        <div className={styles.articleCell}>
          {renderIdentity(post)}
          <div className={styles.tabletMeta}>
            <Classification post={post} />
            <PostViews post={post} />
          </div>
        </div>
      ),
    },
    {
      title: dict.adminPosts.colTaxonomy,
      key: "taxonomy",
      responsive: ["xl"],
      width: 188,
      render: (_, post) => <Classification post={post} />,
    },
    {
      title: `${dict.adminPosts.colStatus} / ${dict.adminPosts.colCreatedAt.toLocaleLowerCase(locale)}`,
      key: "status",
      width: 156,
      render: (_, post) => <PostStatus post={post} />,
    },
    {
      title: isVi ? "Lượt xem" : "Views",
      key: "views",
      width: 112,
      responsive: ["xl"],
      render: (_, post) => <PostViews post={post} />,
    },
    {
      title: dict.adminPosts.colActions,
      key: "actions",
      width: canDelete || canUpdate ? 142 : 94,
      align: "right",
      render: (_, post) => renderActions(post),
    },
  ];

  const hasActiveFilters = activeFilterChips.length > 0;

  const emptyStateNode = error ? (
    <AdminEmptyState
      icon={<FileTextOutlined />}
      title={isVi ? "Không tải được danh sách bài viết" : "Unable to load posts"}
      description={getApiErrorMessage(error)}
      action={<Button onClick={() => void mutate()} loading={isValidating}>{dict.admin.refresh}</Button>}
    />
  ) : (
    <AdminEmptyState
      icon={<FileTextOutlined />}
      title={hasActiveFilters ? dict.admin.noResults : dict.adminPosts.emptyTitle}
      description={hasActiveFilters
        ? (isVi ? "Thử từ khóa khác hoặc bỏ bớt bộ lọc." : "Try another search or remove some filters.")
        : canCreate ? dict.adminPosts.emptyDesc : undefined}
      action={
        hasActiveFilters ? (
          <Button
            onClick={resetFilters}
            className="!min-h-[40px] sm:!h-9 !rounded-lg text-xs font-medium"
          >
            {dict.admin.resetFilters}
          </Button>
        ) : canCreate ? (
          <NewPostLink />
        ) : undefined
      }
    />
  );

  return (
    <div className={styles.page}>
      <AdminPageHeader
        title={dict.adminPosts.title}
        subtitle={dict.adminPosts.subtitle}
        count={data ? data.totalCount ?? posts.length : undefined}
        countLabel={dict.common.posts}
        actions={
          <>
            {canCreate && canUpdate && (
              <ImportButton
                resourceType="posts"
                resourceLabel={dict.common.posts}
              />
            )}
            <ContentExportButton
              resourceLabel={dict.common.posts}
              createExport={(format) => createPostExport(filters, format)}
            />
            <Button
              icon={<ReloadOutlined />}
              aria-label={dict.admin.refresh}
              onClick={() => void mutate()}
              loading={isValidating}
            >
              {dict.admin.refresh}
            </Button>
            {canDelete && (
              <Link href="/admin/posts/trash" className={styles.trash}>
                <DeleteOutlined /> {isVi ? "Thùng rác" : "Trash"}
              </Link>
            )}
            {canCreate && <NewPostLink />}
          </>
        }
      />

      <div className={styles.controls}>
        <div className={styles.quickFilters}>
          <div role="group" aria-label={dict.adminPosts.colStatus} className={styles.states}>
            {[
              { value: "", label: dict.common.all, icon: <FileTextOutlined /> },
              { value: "published", label: isVi ? "Đã xuất bản" : dict.admin.published, icon: <CheckCircleOutlined /> },
              { value: "scheduled", label: isVi ? "Đã lên lịch" : "Scheduled", icon: <ScheduleOutlined /> },
              { value: "draft", label: dict.admin.draft, icon: <EditOutlined /> },
              { value: "archived", label: isVi ? "Lưu trữ" : "Archived", icon: <InboxOutlined /> },
            ].map(({ value, label, icon }) => (
              <button
                key={value}
                type="button"
                aria-pressed={(scheduledAfter ? "scheduled" : selectedStatuses[0] ?? "") === value}
                onClick={() => applyFilters(value === "scheduled"
                  ? { selectedStatuses: ["published"], scheduledAfter: new Date().toISOString() }
                  : { selectedStatuses: value ? [value] : [], scheduledAfter: undefined })}
              >
                {icon} {label}
              </button>
            ))}
          </div>
          <button
            type="button"
            className={styles.featured}
            aria-label={dict.adminPosts.featuredOnly}
            title={dict.adminPosts.featuredOnly}
            aria-pressed={isFeatured === true}
            onClick={() => applyFilters({ isFeatured: isFeatured === true ? undefined : true })}
          >
            {isFeatured ? <StarFilled /> : <StarOutlined />}
            {dict.adminPosts.featuredOnly}
          </button>
        </div>

        <AdminFilterBar
          search={{
            value: search,
            onChange: setSearch,
            placeholder: dict.adminPosts.searchPlaceholder,
          }}
          filters={
            <Select
              aria-label={dict.adminPosts.filterCategory}
              placeholder={dict.adminPosts.filterCategory}
              value={
                selectedCategoryIds.length > 0
                  ? selectedCategoryIds[0]
                  : undefined
              }
              onChange={(val) =>
                applyFilters({ selectedCategoryIds: val ? [Number(val)] : [] })
              }
              allowClear
              showSearch
              optionFilterProp="label"
              className="w-full sm:w-52"
              options={categories.map((c) => ({
                label: c.name,
                value: c.id,
              }))}
            />
          }
          showAdvanced={showAdvanced}
          onToggleAdvanced={() => setShowAdvanced((prev) => !prev)}
          activeFilterChips={activeFilterChips}
          onReset={resetFilters}
          advanced={
            <div className="space-y-3">
              <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-3">
                <div>
                  <label className="mb-1.5 block text-[13px] font-medium text-text-secondary">
                    {dict.adminPosts.filterTag}
                  </label>
                  <Select
                    aria-label={dict.adminPosts.filterTag}
                    mode="multiple"
                    maxTagCount="responsive"
                    placeholder={dict.adminPosts.tagsPlaceholder}
                    value={selectedTagIds}
                    onChange={(val) => applyFilters({ selectedTagIds: val })}
                    allowClear
                    className="w-full text-xs"
                    showSearch
                    optionFilterProp="label"
                    options={tagOptions}
                    filterOption={(input, option) => {
                      const label = String(option?.label ?? "").toLowerCase();
                      const name = String(option?.name ?? "").toLowerCase();
                      const term = input.toLowerCase();
                      return label.includes(term) || name.includes(term);
                    }}
                    tagRender={(props) => {
                      const { label, value, closable, onClose } = props;
                      return (
                        <Tag
                          closable={closable}
                          onClose={onClose}
                          className="!rounded-md mr-1 my-0.5 font-medium text-[11px] !border-0 bg-[var(--primary-light)] text-[#235c52] dark:text-[#34d399]"
                        >
                          {resolveTagDisplayLabel(value, label, tagMap)}
                        </Tag>
                      );
                    }}
                  />
                </div>

                <div>
                  <label className="mb-1.5 block text-[13px] font-medium text-text-secondary">
                    {dict.adminPosts.filterSeries}
                  </label>
                  <Select
                    aria-label={dict.adminPosts.filterSeries}
                    mode="multiple"
                    maxTagCount="responsive"
                    placeholder={dict.adminPosts.seriesPlaceholder}
                    value={selectedSeriesIds}
                    onChange={(val) => applyFilters({ selectedSeriesIds: val })}
                    allowClear
                    className="w-full text-xs"
                    showSearch
                    optionFilterProp="label"
                    options={seriesOptions}
                    filterOption={(input, option) => {
                      const label = String(option?.label ?? "").toLowerCase();
                      const title = String(option?.title ?? "").toLowerCase();
                      const term = input.toLowerCase();
                      return label.includes(term) || title.includes(term);
                    }}
                    tagRender={(props) => {
                      const { label, value, closable, onClose } = props;
                      return (
                        <Tag
                          closable={closable}
                          onClose={onClose}
                          className="!rounded-md mr-1 my-0.5 font-medium text-[11px] !border !border-[var(--border-subtle)] bg-[var(--surface-muted)] text-[var(--foreground)] inline-flex items-center gap-1"
                        >
                          <BranchesOutlined className="text-[10px] text-[var(--text-secondary)]" />
                          <span>
                            {resolveSeriesDisplayLabel(value, label, seriesMap)}
                          </span>
                        </Tag>
                      );
                    }}
                  />
                </div>

                {canReadUsers && (
                  <div>
                    <label className="mb-1.5 block text-[13px] font-medium text-text-secondary">
                      {dict.adminPosts.filterAuthor}
                    </label>
                    <Select
                      aria-label={dict.adminPosts.filterAuthor}
                      optionFilterProp="label"
                      mode="multiple"
                      maxTagCount="responsive"
                      placeholder={dict.adminPosts.filterAuthor}
                      value={selectedAuthorIds}
                      onChange={(val) => applyFilters({ selectedAuthorIds: val })}
                      allowClear
                      className="w-full text-xs"
                      options={authors.map((u) => ({
                        label: `${u.displayName} (@${u.username})`,
                        value: u.id,
                      }))}
                    />
                  </div>
                )}

                <div>
                  <label className="mb-1.5 block text-[13px] font-medium text-text-secondary">
                    {dict.adminPosts.filterFeatured}
                  </label>
                  <Select
                    aria-label={dict.adminPosts.filterFeatured}
                    placeholder={dict.common.all}
                    value={isFeatured}
                    onChange={(val) => applyFilters({ isFeatured: val })}
                    allowClear
                    className="w-full text-xs"
                    options={[
                      { label: dict.adminPosts.featuredOnly, value: true },
                      { label: dict.adminPosts.regularOnly, value: false },
                    ]}
                  />
                </div>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 pt-2 border-t border-[var(--border-subtle)]">
                <div>
                  <label className="mb-1.5 block text-[13px] font-medium text-text-secondary">
                    {dict.adminPosts.dateCreatedRange}
                  </label>
                  <DatePicker.RangePicker
                    placeholder={
                      isVi ? ["Từ ngày", "Đến ngày"] : ["Start date", "End date"]
                    }
                    value={createdDateRange}
                    onChange={(val) =>
                      applyFilters({ createdDateRange: val as DateRange })
                    }
                    format="DD/MM/YYYY"
                    className="w-full !rounded-lg text-xs"
                  />
                </div>

                <div>
                  <label className="mb-1.5 block text-[13px] font-medium text-text-secondary">
                    {dict.adminPosts.datePublishedRange}
                  </label>
                  <DatePicker.RangePicker
                    placeholder={
                      isVi ? ["Từ ngày", "Đến ngày"] : ["Start date", "End date"]
                    }
                    value={publishedDateRange}
                    onChange={(val) =>
                      applyFilters({ publishedDateRange: val as DateRange })
                    }
                    format="DD/MM/YYYY"
                    className="w-full !rounded-lg text-xs"
                  />
                </div>
              </div>
            </div>
          }
        />
      </div>

      {error && posts.length > 0 && (
        <Alert
          type="warning"
          showIcon
          title={isVi ? "Không thể cập nhật danh sách" : "Could not refresh posts"}
          description={getApiErrorMessage(error)}
        />
      )}

      {canDelete && (
        <AdminBulkBar
          count={selectedRowKeys.length}
          itemLabel={dict.common.posts}
          onClear={() => setSelectedRowKeys([])}
          actions={
            <Popconfirm
              title={
                isVi
                  ? `Xóa ${selectedRowKeys.length} bài viết đã chọn?`
                  : `Delete ${selectedRowKeys.length} selected posts?`
              }
              description={<div className="max-w-60">{dict.adminPosts.deleteConfirmDesc}</div>}
              onConfirm={handleBatchDelete}
              okText={dict.common.delete}
              cancelText={dict.common.cancel}
              okButtonProps={{ danger: true }}
            >
              <Button
                danger
                size="small"
                icon={<DeleteOutlined className="text-xs" />}
                loading={deletingMany}
                className="!min-h-[36px] !rounded-lg text-xs font-medium"
              >
                {dict.common.delete}
              </Button>
            </Popconfirm>
          }
        />
      )}

      <AdminDataSurface<PostDto>
        loading={isLoading}
        skeletonRows={7}
        dataSource={posts}
        columns={columns}
        rowKey="id"
        rowSelection={
          canDelete
            ? {
                selectedRowKeys,
                getCheckboxProps: (post) => ({
                  disabled: !canManagePost(access, post, ACTION_BITS.delete),
                  "aria-label": `${isVi ? "Chọn bài viết" : "Select post"} ${post.title}`,
                }),
                onChange: (keys) => setSelectedRowKeys(keys.map(Number)),
              }
            : undefined
        }
        mobileEmpty={emptyStateNode}
        tableLocale={{ emptyText: emptyStateNode }}
        pagination={{
          hasPrev: pageHistory.length > 0,
          hasNext: Boolean(afterCursor),
          onPrev: handlePrev,
          onNext: handleNext,
          count: posts.length,
          currentPage: pageHistory.length + 1,
          itemName: dict.common.posts,
          isLoading: isValidating,
        }}
        renderMobileCard={(post) => (
          <div className={styles.mobileCard}>
            {renderIdentity(post)}
            <Classification post={post} />
            <div className="flex flex-wrap items-center justify-between gap-2">
              <PostStatus post={post} />
              <PostViews post={post} />
            </div>
            {renderActions(post)}
          </div>
        )}
      />
    </div>
  );
}
