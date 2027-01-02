"use client";

import type { Dayjs } from "dayjs";
import { useEffect, useMemo, useState } from "react";
import {
  Alert,
  App,
  Button,
  DatePicker,
  InputNumber,
  Grid,
  Select,
  type TableColumnsType,
} from "antd";
import {
  CheckCircleOutlined,
  CloseCircleOutlined,
  CommentOutlined,
  DeleteOutlined,
  FlagOutlined,
  ClockCircleOutlined,
  ReloadOutlined,
  StopOutlined,
} from "@ant-design/icons";
import { ContentExportButton } from "@/components/admin/ContentExportButton";
import {
  AdminBulkBar,
  AdminDataSurface,
  AdminEmptyState,
  AdminFilterBar,
  AdminPageHeader,
  type AdminFilterChip,
} from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import {
  getApiErrorMessage,
  type AdminCommentParams,
  type CommentDto,
  type CommentStatus,
} from "@/libs/api";
import { createCommentExport } from "@/services/commentExport";
import {
  useAdminComments,
  useDeleteComment,
  useDeleteComments,
  useUpdateCommentStatus,
  useUpdateCommentStatuses,
} from "@/services/commentService";
import { usePublicAuthorProfiles } from "@/services/userService";
import { ACTION_BITS, hasPermission } from "../_layout/permissions";
import { useCurrentAdminAccess } from "../_layout/useAdminAccess";
import {
  CommentActions,
  CommentBadge,
  CommentDetails,
  CommentPost,
  CommentPreview,
} from "./CommentItems";
import styles from "./comments.module.css";

type StatusFilter = "all" | "reported" | CommentStatus;
type DateRange = [Dayjs | null, Dayjs | null] | null;
type PendingAction =
  | { type: "status" | "delete"; id: number }
  | { type: "batch-status"; status: CommentStatus }
  | { type: "batch-delete" }
  | null;

const PAGE_SIZE = 50;

const statusIcons = {
  all: <CommentOutlined />,
  reported: <FlagOutlined />,
  pending: <ClockCircleOutlined />,
  approved: <CheckCircleOutlined />,
  spam: <StopOutlined />,
  rejected: <CloseCircleOutlined />,
};

export default function CommentsPage() {
  const { message, modal } = App.useApp();
  const compact = !Grid.useBreakpoint().lg;
  const [detailId, setDetailId] = useState<number>();
  const { locale, dict } = useLanguage();
  const isVi = locale === "vi";
  const access = useCurrentAdminAccess();

  const canUpdate = hasPermission(access, "comments", ACTION_BITS.update);
  const canDelete = hasPermission(access, "comments", ACTION_BITS.delete);

  const [searchInput, setSearchInput] = useState("");
  const [search, setSearch] = useState("");
  const [status, setStatus] = useState<StatusFilter>("all");
  const statusOptions: { value: StatusFilter; label: string }[] = [
    { value: "all", label: dict.adminComments.filterAll },
    { value: "pending", label: dict.adminComments.filterPending },
    { value: "reported", label: isVi ? "Bị báo cáo" : "Reported" },
    { value: "approved", label: dict.adminComments.filterApproved },
    { value: "spam", label: dict.adminComments.filterSpam },
    { value: "rejected", label: dict.adminComments.filterRejected },
  ];
  const [postId, setPostId] = useState<number | null>(null);
  const [dateRange, setDateRange] = useState<DateRange>(null);
  const [showAdvanced, setShowAdvanced] = useState(false);

  const [before, setBefore] = useState<string>();
  const [after, setAfter] = useState<string>();
  const [currentPage, setCurrentPage] = useState(1);
  const [selection, setSelection] = useState<number[]>([]);
  const [pendingAction, setPendingAction] = useState<PendingAction>(null);

  useEffect(() => {
    const trimmed = searchInput.trim();
    if (trimmed === search) return;
    const timer = setTimeout(() => {
      setSearch(trimmed);
      resetPagination();
    }, 300);
    return () => clearTimeout(timer);
  }, [searchInput, search]);

  const params = useMemo<AdminCommentParams>(
    () => ({
      before,
      after,
      limit: PAGE_SIZE,
      search: search || undefined,
      status: status === "all" || status === "reported" ? undefined : status,
      reported: status === "reported" || undefined,
      postId: postId ?? undefined,
      createdAtFrom: dateRange?.[0]?.startOf("day").toISOString(),
      createdAtTo: dateRange?.[1]?.endOf("day").toISOString(),
    }),
    [after, before, dateRange, postId, search, status],
  );

  const { data, error, isLoading, isValidating, mutate } =
    useAdminComments(params, { keepPreviousData: false });
  const { trigger: updateCommentStatus } = useUpdateCommentStatus();
  const { trigger: updateCommentStatuses } = useUpdateCommentStatuses();
  const { trigger: deleteComment } = useDeleteComment();
  const { trigger: deleteComments } = useDeleteComments();

  const comments = useMemo(() => data?.comments ?? [], [data?.comments]);
  const selectedRows = comments.filter((row) => selection.includes(row.id));
  const selectedRowKeys = selectedRows.map((row) => row.id);
  const active = comments.find((comment) => comment.id === detailId);
  const userIds = useMemo(
    () => [
      ...new Set(
        comments.map((comment) => comment.userId).filter((id) => id > 0),
      ),
    ],
    [comments],
  );
  const { data: authors } = usePublicAuthorProfiles(userIds);
  const authorMap = useMemo(
    () => new Map(authors?.map((author) => [author.id, author]) ?? []),
    [authors],
  );

  function resetPagination() {
    setDetailId(undefined);
    setBefore(undefined);
    setAfter(undefined);
    setCurrentPage(1);
    setSelection([]);
  }

  const resetFilters = () => {
    setSearchInput("");
    setSearch("");
    setStatus("all");
    setPostId(null);
    setDateRange(null);
    resetPagination();
  };

  const refreshAfterModeration = async (removedCount: number, singleId?: number) => {
    setDetailId(undefined);
    setSelection((ids) => singleId === undefined ? [] : ids.filter((id) => id !== singleId));
    if (
      removedCount >= comments.length &&
      currentPage > 1 &&
      data?.before
    ) {
      setBefore(data.before);
      setAfter(undefined);
      setCurrentPage((page) => Math.max(1, page - 1));
      return;
    }
    await mutate();
  };

  const handleStatusChange = async (id: number, nextStatus: CommentStatus) => {
    setPendingAction({ type: "status", id });
    try {
      await updateCommentStatus({ id, status: nextStatus });
      message.success(dict.adminComments.statusUpdated);
      await refreshAfterModeration(status !== "all" && status !== nextStatus ? 1 : 0, id);
    } catch (caught) {
      message.error(getApiErrorMessage(caught, dict.common.errorOccurred));
    } finally {
      setPendingAction(null);
    }
  };

  const handleBatchStatus = async (nextStatus: CommentStatus) => {
    const ids = selectedRows
      .filter((row) => row.status !== nextStatus)
      .map((row) => row.id);
    if (!ids.length) return;
    setPendingAction({ type: "batch-status", status: nextStatus });
    try {
      await updateCommentStatuses({
        ids,
        status: nextStatus,
      });
      message.success(dict.adminComments.bulkUpdated);
      await refreshAfterModeration(status !== "all" ? ids.length : 0);
    } catch (caught) {
      message.error(getApiErrorMessage(caught, dict.common.errorOccurred));
    } finally {
      setPendingAction(null);
    }
  };

  function confirmDelete(comment?: CommentDto) {
    const ids = comment ? [comment.id] : selectedRowKeys;
    if (!ids.length) return;
    modal.confirm({
      title: comment ? dict.adminComments.deleteConfirmTitle : dict.adminComments.bulkDeleteConfirmTitle,
      content: (
        <div className="space-y-2">
          {comment ? (
            <p className="line-clamp-3 wrap-anywhere">#{comment.id} · {comment.content}</p>
          ) : <strong>{ids.length} {itemUnit}</strong>}
          <p>{dict.adminComments.deleteConfirmDesc}</p>
        </div>
      ),
      okText: dict.common.delete,
      cancelText: dict.common.cancel,
      okButtonProps: { danger: true },
      focusable: { autoFocusButton: "cancel" },
      centered: true,
      async onOk() {
        setPendingAction(comment ? { type: "delete", id: comment.id } : { type: "batch-delete" });
        try {
          let removed = 1;
          if (comment) await deleteComment(comment.id);
          else removed = (await deleteComments(ids)).deletedCount;
          message.success(dict.adminComments.deleteSuccess);
          await refreshAfterModeration(removed, comment?.id);
        } catch (caught) {
          message.error(getApiErrorMessage(caught, dict.common.errorOccurred));
        } finally {
          setPendingAction(null);
        }
      },
    });
  }

  function changeStatus(value: StatusFilter) {
    setStatus(value);
    resetPagination();
  }

  function filterChips() {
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

    if (status !== "all") {
      chips.push({
        key: "status",
        label: `${dict.adminComments.colStatus}: ${statusOptions.find((option) => option.value === status)?.label}`,
        onRemove: () => {
          setStatus("all");
          resetPagination();
        },
      });
    }

    if (postId != null) {
      chips.push({
        key: "postId",
        label: `${dict.adminComments.colPost}: #${postId}`,
        onRemove: () => {
          setPostId(null);
          resetPagination();
        },
      });
    }

    if (dateRange?.[0] || dateRange?.[1]) {
      chips.push({
        key: "dateRange",
        label: `${dict.adminComments.dateRange}: ${dateRange[0]?.format("DD/MM/YYYY") ?? "…"} – ${dateRange[1]?.format("DD/MM/YYYY") ?? "…"}`,
        onRemove: () => {
          setDateRange(null);
          resetPagination();
        },
      });
    }

    return chips;
  }

  const activeFilterChips = filterChips();

  const pendingBatchStatus =
    pendingAction?.type === "batch-status" ? pendingAction.status : null;
  const itemUnit = isVi ? "bình luận" : "comments";

  const resolveAuthor = (comment: CommentDto) => {
    const profile = authorMap.get(comment.userId);
    const name =
      comment.authorName ||
      profile?.displayName ||
      profile?.username ||
      (comment.userId > 0
        ? `${isVi ? "Người dùng" : "User"} #${comment.userId}`
        : isVi
          ? "Khách"
          : "Guest");
    const detail =
      comment.authorEmail ||
      profile?.username ||
      (comment.userId > 0
        ? `ID ${comment.userId}`
        : isVi
          ? "Không có tài khoản"
          : "Guest");

    return { comment, avatar: profile?.avatarUrl || undefined, name, detail };
  };

  function moderation(comment?: CommentDto) {
    return {
      busy: !!pendingAction,
      loading: !!comment && !!pendingAction && "id" in pendingAction && pendingAction.id === comment.id,
      onStatus: comment && canUpdate
        ? (next: CommentStatus) => void handleStatusChange(comment.id, next)
        : undefined,
      onDelete: comment && canDelete ? () => confirmDelete(comment) : undefined,
    };
  }

  function renderPreview(comment: CommentDto) {
    return <CommentPreview item={resolveAuthor(comment)} onOpen={() => setDetailId(comment.id)} />;
  }

  function renderActions(comment: CommentDto) {
    return (
      <CommentActions
        status={comment.status}
        onOpen={() => setDetailId(comment.id)}
        {...moderation(comment)}
      />
    );
  }

  const columns: TableColumnsType<CommentDto> = [
    {
      title: dict.adminComments.colContent,
      key: "comment",
      render: (_, row) => renderPreview(row),
    },
    {
      title: dict.adminComments.colPost,
      key: "post",
      width: "24%",
      responsive: ["xl"],
      render: (_, row) => <CommentPost comment={row} />,
    },
    {
      title: dict.adminComments.colStatus,
      key: "status",
      width: 132,
      render: (_, row) => <CommentBadge status={row.status} reports={row.reportCount} />,
    },
    {
      title: dict.adminComments.colActions,
      key: "actions",
      width: 174,
      align: "right",
      render: (_, row) => renderActions(row),
    },
  ];

  const postFilter = (
    <InputNumber
      min={1}
      precision={0}
      controls={false}
      aria-label={dict.adminComments.postIdPlaceholder}
      placeholder={dict.adminComments.postIdPlaceholder}
      value={postId}
      onChange={(value) => {
        setPostId(value);
        resetPagination();
      }}
      className={styles.postFilter}
    />
  );
  const dates: [string, string] = isVi ? ["Từ ngày", "Đến ngày"] : ["Start date", "End date"];
  function changeDates(value: DateRange) {
    setDateRange(value);
    resetPagination();
  }


  const hasActiveFilters = activeFilterChips.length > 0;

  const emptyStateNode = (
    <AdminEmptyState
      icon={<CommentOutlined />}
      title={hasActiveFilters ? dict.admin.noResults : dict.adminComments.emptyTitle}
      description={hasActiveFilters ? dict.adminComments.emptyDesc : undefined}
      action={
        hasActiveFilters ? (
          <Button
            onClick={resetFilters}
            className="!min-h-[40px] sm:!h-9 !rounded-lg text-xs font-medium"
          >
            {dict.admin.resetFilters}
          </Button>
        ) : undefined
      }
    />
  );

  return (
    <div className={`${styles.page} w-full min-w-0 max-w-full space-y-4`}>
      <AdminPageHeader
        title={dict.adminComments.title}
        subtitle={dict.adminComments.subtitle}
        count={data ? Number(data.totalCount ?? comments.length) : undefined}
        countLabel={itemUnit}
        actions={
          <>
            <ContentExportButton
              resourceLabel={itemUnit}
              createExport={(format) =>
                createCommentExport(
                  {
                    search: params.search,
                    status: params.status,
                    postId: params.postId,
                    createdAtFrom: params.createdAtFrom,
                    createdAtTo: params.createdAtTo,
                  },
                  format,
                )
              }
            />
            <Button
              aria-label={dict.admin.refresh}
              icon={<ReloadOutlined />}
              onClick={() => void mutate()}
              loading={isValidating}
            >
              {dict.admin.refresh}
            </Button>
          </>
        }
      />

      <div className={styles.controls}>
        {!compact && (
          <div className={styles.states} role="group" aria-label={dict.adminComments.colStatus}>
            {statusOptions.map(({ value, label }) => (
              <button
                key={value}
                type="button"
                aria-pressed={status === value}
                onClick={() => changeStatus(value)}
              >
                {statusIcons[value]} {label}
              </button>
            ))}
          </div>
        )}
        <AdminFilterBar
          search={{
            value: searchInput,
            onChange: setSearchInput,
            placeholder: dict.adminComments.searchPlaceholder,
          }}
          filters={compact ? (
            <Select<StatusFilter, (typeof statusOptions)[number]>
              aria-label={dict.adminComments.colStatus}
              value={status}
              onChange={changeStatus}
              options={statusOptions}
              optionRender={(option) => (
                <span className="flex items-center gap-2">
                  {statusIcons[option.data.value]} {option.label}
                </span>
              )}
            />
          ) : (
            <>
              {postFilter}
              <DatePicker.RangePicker
                value={dateRange}
                onChange={changeDates}
                format="DD/MM/YYYY"
                placeholder={dates}
                className={styles.range}
              />
            </>
          )}
          showAdvanced={showAdvanced}
          onToggleAdvanced={() => setShowAdvanced((prev) => !prev)}
          advanced={compact && (
            <div className={styles.extra}>
              {postFilter}
              {dates.map((label, index) => (
                <DatePicker
                  key={label}
                  aria-label={label}
                  placeholder={label}
                  format="DD/MM/YYYY"
                  value={dateRange?.[index]}
                  minDate={index === 1 ? dateRange?.[0] ?? undefined : undefined}
                  maxDate={index === 0 ? dateRange?.[1] ?? undefined : undefined}
                  onChange={(value) => changeDates(index === 0
                    ? [value, dateRange?.[1] ?? null]
                    : [dateRange?.[0] ?? null, value])}
                />
              ))}
            </div>
          )}
          activeFilterChips={activeFilterChips}
          onReset={resetFilters}
        />
      </div>

      {(canUpdate || canDelete) && (
        <AdminBulkBar
          count={selectedRowKeys.length}
          itemLabel={itemUnit}
          onClear={() => setSelection([])}
          actions={
            <>
              {canUpdate && (["approved", "rejected", "spam"] as const).map((target) => (
                <Button
                  key={target}
                  type={target === "approved" ? "primary" : "default"}
                  icon={statusIcons[target]}
                  onClick={() => void handleBatchStatus(target)}
                  loading={pendingBatchStatus === target}
                  disabled={!!pendingAction || selectedRows.every((row) => row.status === target)}
                  className="min-h-10!"
                >
                  {target === "approved" ? dict.adminComments.bulkApprove
                    : target === "spam" ? dict.adminComments.bulkSpam : dict.adminComments.bulkReject}
                </Button>
              ))}
              {canDelete && (
                <Button
                  danger
                  icon={<DeleteOutlined />}
                  loading={pendingAction?.type === "batch-delete"}
                  disabled={!!pendingAction}
                  onClick={() => confirmDelete()}
                  className="min-h-10!"
                >
                  {dict.adminComments.bulkDelete}
                </Button>
              )}
            </>
          }
        />
      )}

      {error ? (
        <Alert
          showIcon
          type="error"
          title={dict.common.cannotLoadData}
          description={getApiErrorMessage(error, dict.common.errorOccurred)}
          action={
            <Button size="small" onClick={() => void mutate()}>
              {dict.common.retry}
            </Button>
          }
        />
      ) : null}

      {(!error || data) && <AdminDataSurface<CommentDto>
        loading={isLoading}
        skeletonRows={7}
        dataSource={comments}
        columns={columns}
        rowKey="id"
        rowSelection={
          canUpdate || canDelete
            ? {
                selectedRowKeys,
                getCheckboxProps: (row) => ({
                  disabled: !!pendingAction,
                  "aria-label": `${isVi ? "Chọn bình luận" : "Select comment"} #${row.id}`,
                }),
                onChange: (keys) => setSelection(keys.map(Number)),
              }
            : undefined
        }
        mobileEmpty={emptyStateNode}
        tableLocale={{ emptyText: emptyStateNode }}
        pagination={{
          hasPrev: Boolean(data?.before),
          hasNext: Boolean(data?.after),
          onPrev: () => {
            if (!data?.before) return;
            setBefore(data.before);
            setAfter(undefined);
            setCurrentPage((page) => Math.max(1, page - 1));
            setSelection([]);
          },
          onNext: () => {
            if (!data?.after) return;
            setAfter(data.after);
            setBefore(undefined);
            setCurrentPage((page) => page + 1);
            setSelection([]);
          },
          count: comments.length,
          currentPage,
          itemName: itemUnit,
          isLoading: isValidating,
        }}
        renderMobileCard={(comment) => (
          <div className="space-y-3">
            {renderPreview(comment)}
            <div className="flex flex-wrap items-center justify-between gap-2">
              <CommentBadge status={comment.status} reports={comment.reportCount} />
              {renderActions(comment)}
            </div>
          </div>
        )}
      />}
      <CommentDetails
        item={active ? resolveAuthor(active) : undefined}
        onClose={() => setDetailId(undefined)}
        {...moderation(active)}
      />
    </div>
  );
}
