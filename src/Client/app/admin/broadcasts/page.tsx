"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import Link from "next/link";
import type { Dayjs } from "dayjs";
import {
  Alert,
  App,
  Button,
  DatePicker,
  Grid,
  Popconfirm,
  Select,
  Space,
  Tooltip,
  type TableColumnsType,
} from "antd";
import {
  BarChartOutlined,
  CheckCircleOutlined,
  ClockCircleOutlined,
  DeleteOutlined,
  EyeOutlined,
  CloseCircleOutlined,
  NotificationOutlined,
  ReloadOutlined,
  ThunderboltOutlined,
} from "@ant-design/icons";
import { CommunicationHubNav } from "@/components/admin/CommunicationHubNav";
import { ContentExportButton } from "@/components/admin/ContentExportButton";
import {
  AdminBulkBar,
  AdminDataSurface,
  AdminEmptyState,
  AdminFilterBar,
  AdminPageHeader,
  AdminStatusBadge,
  type AdminFilterChip,
} from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import { useBroadcastJobSocket } from "@/hooks/useBroadcastJobSocket";
import { getApiErrorMessage } from "@/libs/api";
import {
  applyBroadcastJobSocketMessage,
  createBroadcastExport,
  useBroadcasts,
  useDeleteBroadcast,
  useDeleteManyBroadcasts,
  type BroadcastJobStatus,
  type BroadcastJobSocketMessage,
  type BroadcastListParams,
  type BroadcastRecord,
} from "@/services/broadcastService";
import { ACTION_BITS, hasPermission } from "../_layout/permissions";
import { useCurrentAdminAccess } from "../_layout/useAdminAccess";

import {
  CampaignIdentity, CampaignMetrics, DeliveryProgress, NewCampaignLink, campaignStatus,
} from "@/components/admin/broadcast/CampaignOverview";

const { RangePicker } = DatePicker;
const PAGE_SIZE = 20;

type StatusFilter = "all" | BroadcastJobStatus;
type ScheduleFilter = "all" | "scheduled" | "immediate";

function formatDate(value: string | undefined, english: boolean) {
  if (!value) return "—";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "—";
  return new Intl.DateTimeFormat(english ? "en-US" : "vi-VN", {
    dateStyle: "short",
    timeStyle: "short",
  }).format(date);
}

function isDeletableBroadcast(record: BroadcastRecord) {
  return ["Completed", "Failed", "Cancelled"].includes(record.status);
}

export default function BroadcastsPage() {
  const { message } = App.useApp();
  const { locale, dict } = useLanguage();
  const english = locale === "en";
  const text = (vi: string, en: string) => (english ? en : vi);

  const statusMeta = useMemo(() => campaignStatus(english), [english]);

  const access = useCurrentAdminAccess();
  const canCreate = hasPermission(access, "notifications", ACTION_BITS.update);
  const canDelete = hasPermission(access, "notifications", ACTION_BITS.delete);
  const [jobIdInput, setJobIdInput] = useState("");
  const [jobId, setJobId] = useState("");
  const [status, setStatus] = useState<StatusFilter>("all");
  const [schedule, setSchedule] = useState<ScheduleFilter>("all");
  const compact = !Grid.useBreakpoint().sm;
  const dates: [string, string] = [text("Từ ngày", "From date"), text("Đến ngày", "To date")];
  const [dateRange, setDateRange] = useState<[Dayjs | null, Dayjs | null] | null>(null);
  const [before, setBefore] = useState<string>();
  const [after, setAfter] = useState<string>();
  const [currentPage, setCurrentPage] = useState(1);
  const [realtimeUpdates, setRealtimeUpdates] = useState<
    Record<string, BroadcastJobSocketMessage>
  >({});
  const [selectedRowKeys, setSelectedRowKeys] = useState<string[]>([]);
  const [pendingDeleteId, setPendingDeleteId] = useState<string>();

  const resetPagination = () => {
    setBefore(undefined);
    setAfter(undefined);
    setCurrentPage(1);
    setSelectedRowKeys([]);
  };

  function changeDates(value: [Dayjs | null, Dayjs | null] | null) {
    setDateRange(value?.[0] || value?.[1] ? value : null);
    resetPagination();
  }

  useEffect(() => {
    const trimmed = jobIdInput.trim();
    if (trimmed === jobId) return;
    const timer = window.setTimeout(() => {
      setJobId(trimmed);
      setBefore(undefined);
      setAfter(undefined);
      setCurrentPage(1);
      setSelectedRowKeys([]);
    }, 300);
    return () => window.clearTimeout(timer);
  }, [jobIdInput, jobId]);

  const resetFilters = () => {
    setJobIdInput("");
    setJobId("");
    setStatus("all");
    setSchedule("all");
    setDateRange(null);
    resetPagination();
  };

  const params = useMemo<BroadcastListParams>(
    () => ({
      before,
      after,
      limit: PAGE_SIZE,
      jobId: jobId || undefined,
      status: status === "all" ? undefined : status,
      isScheduled: schedule === "all" ? undefined : schedule === "scheduled",
      createdAtFrom: dateRange?.[0]?.startOf("day").toISOString(),
      createdAtTo: dateRange?.[1]?.endOf("day").toISOString(),
    }),
    [after, before, dateRange, jobId, schedule, status],
  );

  const { data, error, isLoading, isValidating, mutate } = useBroadcasts(params);
  const { trigger: deleteBroadcast } = useDeleteBroadcast();
  const { trigger: deleteManyBroadcasts, isMutating: deletingMany } =
    useDeleteManyBroadcasts();
  const baseBroadcasts = useMemo(
    () => data?.broadcasts ?? [],
    [data?.broadcasts],
  );
  const broadcasts = useMemo(
    () =>
      baseBroadcasts.map((broadcast) => {
        const update = realtimeUpdates[broadcast.id];
        return update
          ? applyBroadcastJobSocketMessage(broadcast, update)
          : broadcast;
      }),
    [baseBroadcasts, realtimeUpdates],
  );

  const handleSocketMessage = useCallback(
    (socketMessage: BroadcastJobSocketMessage) => {
      if (
        socketMessage.type !== "broadcast-job-changed" ||
        !socketMessage.jobId
      )
        return;
      setRealtimeUpdates((current) => ({
        ...current,
        [socketMessage.jobId!]: socketMessage,
      }));
    },
    [],
  );
  useBroadcastJobSocket(
    baseBroadcasts.map((broadcast) => broadcast.id),
    handleSocketMessage,
  );

  const activeJobsCount = useMemo(
    () =>
      broadcasts.filter(
        (b) => b.status === "Pending" || b.status === "Processing",
      ).length,
    [broadcasts],
  );

  const totalSucceeded = useMemo(
    () => broadcasts.reduce((acc, b) => acc + (b.succeeded || 0), 0),
    [broadcasts],
  );

  const removeRealtimeUpdates = (ids: string[]) => {
    setRealtimeUpdates((current) => {
      const next = { ...current };
      ids.forEach((id) => delete next[id]);
      return next;
    });
  };

  const refreshAfterDelete = async (deletedCount: number) => {
    setSelectedRowKeys([]);
    if (deletedCount >= broadcasts.length && currentPage > 1 && data?.before) {
      setBefore(data.before);
      setAfter(undefined);
      setCurrentPage((page) => Math.max(1, page - 1));
      return;
    }
    await mutate();
  };

  const handleDelete = async (id: string) => {
    setPendingDeleteId(id);
    try {
      await deleteBroadcast(id);
      removeRealtimeUpdates([id]);
      message.success(
        text("Đã xóa lịch sử gửi tin.", "Broadcast history deleted."),
      );
      await refreshAfterDelete(1);
    } catch (actionError) {
      message.error(
        getApiErrorMessage(
          actionError,
          text("Không thể xóa chiến dịch.", "Unable to delete the broadcast."),
        ),
      );
    } finally {
      setPendingDeleteId(undefined);
    }
  };

  const handleDeleteMany = async () => {
    if (selectedRowKeys.length === 0) return;

    try {
      const ids = [...selectedRowKeys];
      const result = await deleteManyBroadcasts(ids);
      removeRealtimeUpdates(ids);
      message.success(
        english
          ? `Deleted ${result.deletedCount} broadcasts.`
          : `Đã xóa ${result.deletedCount} chiến dịch.`,
      );
      await refreshAfterDelete(result.deletedCount);
    } catch (actionError) {
      message.error(
        getApiErrorMessage(
          actionError,
          text(
            "Không thể xóa các chiến dịch đã chọn.",
            "Unable to delete the selected broadcasts.",
          ),
        ),
      );
    }
  };

  const activeFilterChips = useMemo<AdminFilterChip[]>(() => {
    const chips: AdminFilterChip[] = [];
    if (jobId) {
      chips.push({
        key: "jobId",
        label: `ID: #${jobId}`,
        onRemove: () => {
          setJobIdInput("");
          setJobId("");
          resetPagination();
        },
      });
    }
    if (status !== "all") {
      chips.push({
        key: "status",
        label: `${dict.common.status}: ${statusMeta[status].label}`,
        onRemove: () => {
          setStatus("all");
          resetPagination();
        },
      });
    }
    if (schedule !== "all") {
      chips.push({
        key: "schedule",
        label: `${english ? "Schedule" : "Lịch gửi"}: ${
          schedule === "scheduled"
            ? english
              ? "Scheduled"
              : "Đã lên lịch"
            : english
              ? "Immediate"
              : "Gửi ngay"
        }`,
        onRemove: () => {
          setSchedule("all");
          resetPagination();
        },
      });
    }
    if (dateRange) {
      chips.push({
        key: "dateRange",
        label: `${dateRange[0]?.format("DD/MM/YYYY") ?? "…"} – ${dateRange[1]?.format("DD/MM/YYYY") ?? "…"}`,
        onRemove: () => {
          setDateRange(null);
          resetPagination();
        },
      });
    }
    return chips;
  }, [dateRange, dict.common.status, english, jobId, schedule, status, statusMeta]);

  const itemUnit = text("chiến dịch", "campaigns");

  const campaignDates = (record: BroadcastRecord) => (
    <div className="flex flex-wrap justify-between gap-x-2 gap-y-1 text-xs text-text-secondary tabular-nums">
      <span>{formatDate(record.createdAt, english)}</span>
      <span>{record.scheduledAt
        ? <><ClockCircleOutlined /> {formatDate(record.scheduledAt, english)}</>
        : text("Gửi ngay", "Immediate")}</span>
    </div>
  );

  const columns: TableColumnsType<BroadcastRecord> = [
    {
      title: text("Chiến dịch", "Broadcast campaign"),
      key: "broadcast",
      minWidth: 230,
      render: (_, record) => (
        <div className="max-w-56 lg:max-w-72 xl:max-w-md">
          <CampaignIdentity job={record} />
          <div className="mt-2 min-[1200px]:hidden">{campaignDates(record)}</div>
        </div>
      ),
    },
    {
      title: text("Trạng thái", "Status"),
      dataIndex: "status",
      key: "status",
      width: 120,
      render: (value: BroadcastJobStatus) => {
        const meta = statusMeta[value] ?? statusMeta.Pending;
        return <AdminStatusBadge tone={meta.tone} label={meta.label} />;
      },
    },
    {
      title: text("Đã xử lý", "Processed"),
      key: "progress",
      width: 164,
      render: (_, record) => <DeliveryProgress job={record} />,
    },
    {
      title: text("Ngày tạo và lịch gửi", "Created / Schedule"),
      key: "schedule",
      responsive: ["xl"],
      width: 178,
      render: (_, record) => (
        <div className="space-y-1 text-[13px] tabular-nums">
          <div>{formatDate(record.createdAt, english)}</div>
          <div className="flex items-center gap-1.5 text-xs text-text-secondary">
            {record.scheduledAt ? (
              <><ClockCircleOutlined /> {formatDate(record.scheduledAt, english)}</>
            ) : text("Gửi ngay", "Immediate")}
          </div>
        </div>
      ),
    },
    {
      title: text("Thao tác", "Actions"),
      key: "actions",
      fixed: "right",
      width: 204,
      align: "right",
      render: (_, record) => {
        const deletable = isDeletableBroadcast(record);
        return (
          <Space size={4}>
            <Link
              href={`/admin/broadcasts/${record.id}/tracking`}
              aria-label={dict.broadcastTracking.title}
              className="inline-flex min-h-9 items-center justify-center gap-1.5 rounded-lg bg-[var(--primary-light)] px-2.5 text-xs font-medium whitespace-nowrap text-primary-ink hover:underline focus-visible:ring-2"
            >
              <BarChartOutlined />
              {text("Hiệu quả", "Results")}
            </Link>
            <Tooltip title={text("Xem báo cáo chi tiết", "View detailed report")}>
              <Link
                href={`/admin/broadcasts/${record.id}`}
                aria-label={text("Xem báo cáo chi tiết", "View detailed report")}
                className="inline-flex min-w-[36px] min-h-[36px] h-9 w-9 items-center justify-center rounded-lg text-[var(--text-secondary)] hover:text-[#235c52] dark:hover:text-[#34d399] hover:bg-[var(--primary-light)] transition-colors no-underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
              >
                <EyeOutlined className="text-xs" />
              </Link>
            </Tooltip>
            {canDelete &&
              (deletable ? (
                <Popconfirm
                  title={text(
                    "Xóa lịch sử gửi tin?",
                    "Delete broadcast history?",
                  )}
                  description={text(
                    "Lịch sử gửi và danh sách người nhận của chiến dịch này sẽ bị xóa. Số liệu thống kê tương tác của các liên kết đã gửi vẫn được giữ lại.",
                    "This campaign's history and recipient list will be deleted. Interaction analytics for sent links will be retained.",
                  )}
                  okText={text("Xóa", "Delete")}
                  cancelText={text("Hủy", "Cancel")}
                  okButtonProps={{ danger: true }}
                  onConfirm={() => void handleDelete(record.id)}
                >
                  <Tooltip title={text("Xóa vĩnh viễn", "Delete permanently")}>
                    <Button
                      type="text"
                      size="small"
                      danger
                      aria-label={text("Xóa vĩnh viễn", "Delete permanently")}
                      icon={<DeleteOutlined className="text-xs" />}
                      loading={pendingDeleteId === record.id}
                      disabled={pendingDeleteId != null || deletingMany}
                      className="hover:!bg-rose-50 dark:hover:!bg-rose-950/40 !min-w-[36px] !min-h-[36px] !h-9 !w-9 rounded-lg"
                    />
                  </Tooltip>
                </Popconfirm>
              ) : (
                <Tooltip
                  title={text(
                    "Chỉ có thể xóa chiến dịch đã hoàn tất hoặc thất bại",
                    "Only completed or failed broadcasts can be deleted",
                  )}
                >
                  <span>
                    <Button
                      type="text"
                      size="small"
                      danger
                      disabled
                      aria-label={text("Xóa vĩnh viễn", "Delete permanently")}
                      icon={<DeleteOutlined className="text-xs" />}
                      className="!min-w-[36px] !min-h-[36px] !h-9 !w-9 rounded-lg"
                    />
                  </span>
                </Tooltip>
              ))}
          </Space>
        );
      },
    },
  ];

  const hasActiveFilters = activeFilterChips.length > 0;

  const emptyStateNode = (
    <AdminEmptyState
      icon={<NotificationOutlined />}
      title={hasActiveFilters
        ? text("Không tìm thấy chiến dịch", "No matching campaigns")
        : text("Chưa có chiến dịch", "No campaigns yet")}
      description={hasActiveFilters
        ? text("Thử đổi mã chiến dịch hoặc bỏ bớt bộ lọc.", "Try another campaign ID or remove some filters.")
        : text("Các chiến dịch Email và Telegram sẽ xuất hiện ở đây.", "Email and Telegram campaigns will appear here.")}
      action={
        hasActiveFilters ? (
          <Button
            onClick={resetFilters}
            className="!min-h-[40px] sm:!h-9 !rounded-lg text-xs font-medium"
          >
            {dict.admin.resetFilters}
          </Button>
        ) : canCreate ? (
          <NewCampaignLink />
        ) : undefined
      }
    />
  );

  return (
    <div className="space-y-4 w-full min-w-0 max-w-full">
      <AdminPageHeader
        title={text("Lịch sử gửi tin", "Broadcast History")}
        subtitle={text(
          "Theo dõi tiến độ các chiến dịch Email và Telegram. Số liệu bên dưới tính trên trang hiện tại.",
          "Track email and Telegram campaigns. Totals reflect the current page.",
        )}
        actions={
          <>
            <ContentExportButton
              resourceLabel={text("lịch sử gửi tin", "broadcast history")}
              createExport={(format) =>
                createBroadcastExport(
                  {
                    jobId: params.jobId,
                    status: params.status,
                    isScheduled: params.isScheduled,
                    createdAtFrom: params.createdAtFrom,
                    createdAtTo: params.createdAtTo,
                  },
                  format,
                )
              }
            />
            <Button
              aria-label={text("Làm mới", "Refresh")}
              icon={<ReloadOutlined />}
              loading={isValidating}
              onClick={() => void mutate()}
              className="!min-h-[44px] sm:!min-h-[36px] sm:!h-9 !rounded-lg !border-[var(--border-subtle)] !bg-[var(--surface-card)] hover:!bg-[var(--surface-muted)] text-xs font-medium !text-[var(--foreground)]"
            >
              {text("Làm mới", "Refresh")}
            </Button>
            {canCreate && <NewCampaignLink />}
          </>
        }
      />

      <CommunicationHubNav activeKey="broadcasts">
        <AdminFilterBar
          search={{
            value: jobIdInput,
            onChange: setJobIdInput,
            placeholder: text(
              "Tìm theo mã chiến dịch...",
              "Search by campaign ID...",
            ),
            className: "sm:max-lg:!basis-[46%] sm:max-lg:!max-w-none lg:w-52",
          }}
          filters={
            <>
              <Select<StatusFilter>
                value={status}
                onChange={(value) => {
                  setStatus(value);
                  resetPagination();
                }}
                aria-label={dict.common.status}
                className="w-full sm:max-lg:flex-[1_1_46%] lg:w-36 !h-9 text-xs"
                options={[
                  {
                    value: "all",
                    label: text("Tất cả trạng thái", "All statuses"),
                  },
                  ...Object.entries(statusMeta).map(([val, meta]) => ({
                    value: val as StatusFilter,
                    label: meta.label,
                  })),
                ]}
              />
              <Select<ScheduleFilter>
                value={schedule}
                onChange={(value) => {
                  setSchedule(value);
                  resetPagination();
                }}
                aria-label={text("Lịch gửi", "Schedule")}
                className="w-full sm:max-lg:flex-[1_1_46%] lg:w-36 !h-9 text-xs"
                options={[
                  { value: "all", label: text("Mọi lịch gửi", "All schedules") },
                  {
                    value: "scheduled",
                    label: text("Đã lên lịch", "Scheduled"),
                  },
                  { value: "immediate", label: text("Gửi ngay", "Immediate") },
                ]}
              />
              {compact ? (
                <div className="grid w-full grid-cols-2 gap-2">
                  {dates.map((label, index) => (
                    <DatePicker
                      key={label}
                      aria-label={label}
                      placeholder={label}
                      format="DD/MM/YYYY"
                      inputReadOnly
                      value={dateRange?.[index] ?? null}
                      minDate={index === 1 ? dateRange?.[0] ?? undefined : undefined}
                      maxDate={index === 0 ? dateRange?.[1] ?? undefined : undefined}
                      onChange={(value) => changeDates(index === 0
                        ? [value, dateRange?.[1] ?? null]
                        : [dateRange?.[0] ?? null, value])}
                    />
                  ))}
                </div>
              ) : (
                <RangePicker
                  className="w-full sm:max-lg:flex-[1_1_46%] lg:w-60 !h-9 text-xs !rounded-lg !border-[var(--border-subtle)]"
                  value={dateRange}
                  format="DD/MM/YYYY"
                  placeholder={dates}
                  onChange={changeDates}
                />
              )}
            </>
          }
          activeFilterChips={activeFilterChips}
          onReset={resetFilters}
        />
      </CommunicationHubNav>

      <CampaignMetrics
        loading={isLoading || Boolean(error && !data)}
        items={[
          { label: text("Chiến dịch", "Campaigns"), icon: <NotificationOutlined />, value: broadcasts.length, tone: "blue" },
          { label: text("Chờ và đang gửi", "Pending or sending"), icon: <ThunderboltOutlined />, value: activeJobsCount, tone: "amber" },
          { label: text("Tin đã tiếp nhận", "Messages accepted"), icon: <CheckCircleOutlined />, value: totalSucceeded },
          { label: text("Lỗi tiếp nhận", "Queue failures"), icon: <CloseCircleOutlined />, value: broadcasts.reduce((sum, job) => sum + job.failed, 0), tone: "red" },
        ]}
      />

      {error && (
        <Alert
          showIcon
          type="error"
          title={text(
            "Không thể tải lịch sử gửi tin",
            "Unable to load broadcast history",
          )}
          description={getApiErrorMessage(error)}
          action={
            <Button size="small" onClick={() => void mutate()}>
              {text("Thử lại", "Retry")}
            </Button>
          }
        />
      )}

      {canDelete && (
        <AdminBulkBar
          count={selectedRowKeys.length}
          itemLabel={text("chiến dịch đã kết thúc", "finished broadcasts")}
          onClear={() => setSelectedRowKeys([])}
          actions={
            <Popconfirm
              title={text(
                "Xóa nhiều chiến dịch?",
                "Delete selected broadcasts?",
              )}
              description={
                english
                  ? `Delete history for ${selectedRowKeys.length} broadcasts? Sent links and interaction data will be retained.`
                  : `Xóa lịch sử của ${selectedRowKeys.length} chiến dịch? Liên kết đã gửi và dữ liệu tương tác vẫn được lưu.`
              }
              onConfirm={handleDeleteMany}
              okText={text("Xóa", "Delete")}
              cancelText={text("Hủy", "Cancel")}
              okButtonProps={{ danger: true }}
            >
              <Button
                danger
                size="small"
                icon={<DeleteOutlined className="text-xs" />}
                loading={deletingMany}
                disabled={pendingDeleteId != null}
                className="!min-h-[36px] !rounded-lg text-xs font-medium"
              >
                {text("Xóa đã chọn", "Delete selected")}
              </Button>
            </Popconfirm>
          }
        />
      )}

      <AdminDataSurface<BroadcastRecord>
        loading={isLoading}
        skeletonRows={7}
        dataSource={broadcasts}
        columns={columns}
        rowKey="id"
        rowSelection={
          canDelete
            ? {
                selectedRowKeys,
                onChange: (keys) => setSelectedRowKeys(keys as string[]),
                getCheckboxProps: (record) => ({
                  disabled:
                    !isDeletableBroadcast(record) ||
                    pendingDeleteId != null ||
                    deletingMany,
                }),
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
            setSelectedRowKeys([]);
          },
          onNext: () => {
            if (!data?.after) return;
            setAfter(data.after);
            setBefore(undefined);
            setCurrentPage((page) => page + 1);
            setSelectedRowKeys([]);
          },
          count: broadcasts.length,
          currentPage,
          itemName: itemUnit,
          isLoading: isValidating,
        }}
        renderMobileCard={(record) => {
          const meta = statusMeta[record.status] ?? statusMeta.Pending;
          const deletable = isDeletableBroadcast(record);

          return (
            <div className="space-y-2.5">
              <div className="flex items-start justify-between gap-2">
                <CampaignIdentity job={record} />
                <AdminStatusBadge tone={meta.tone} label={meta.label} />
              </div>

              <DeliveryProgress job={record} />
              {campaignDates(record)}

              <div className="flex flex-wrap items-center justify-end gap-1.5 pt-1 border-t border-[var(--border-subtle)]">
                <Link
                  href={`/admin/broadcasts/${record.id}/tracking`}
                  className="inline-flex items-center gap-1 min-h-[36px] px-2.5 rounded-lg text-xs font-medium text-[#235c52] dark:text-[#34d399] hover:bg-[var(--primary-light)] no-underline"
                >
                  <BarChartOutlined className="text-xs" />
                  <span>{dict.broadcastTracking.title}</span>
                </Link>
                <Link
                  href={`/admin/broadcasts/${record.id}`}
                  className="inline-flex items-center gap-1 min-h-[36px] px-2.5 rounded-lg text-xs font-medium text-[var(--text-secondary)] hover:text-[#235c52] dark:hover:text-[#34d399] hover:bg-[var(--primary-light)] no-underline"
                >
                  <EyeOutlined className="text-xs" />
                  <span>{text("Chi tiết", "Details")}</span>
                </Link>
                {canDelete && deletable && (
                  <Popconfirm
                    title={text(
                      "Xóa lịch sử gửi tin?",
                      "Delete broadcast history?",
                    )}
                    description={text(
                      "Lịch sử gửi và danh sách người nhận của chiến dịch này sẽ bị xóa. Số liệu thống kê tương tác của các liên kết đã gửi vẫn được giữ lại.",
                      "This campaign's history and recipient list will be deleted. Interaction analytics for sent links will be retained.",
                    )}
                    okText={text("Xóa", "Delete")}
                    cancelText={text("Hủy", "Cancel")}
                    okButtonProps={{ danger: true }}
                    onConfirm={() => void handleDelete(record.id)}
                  >
                    <Button
                      type="text"
                      size="small"
                      danger
                      icon={<DeleteOutlined className="text-xs" />}
                      loading={pendingDeleteId === record.id}
                      disabled={pendingDeleteId != null || deletingMany}
                      className="!min-h-[36px] px-2.5 text-xs"
                    >
                      {text("Xóa", "Delete")}
                    </Button>
                  </Popconfirm>
                )}
              </div>
            </div>
          );
        }}
      />
    </div>
  );
}
