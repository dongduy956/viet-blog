"use client";

import { useCallback, useMemo, useState } from "react";
import { useParams } from "next/navigation";
import {
  Alert,
  App,
  Button,
  Card,
  Segmented,
  Input,
  Table,
  Tabs,
  Typography,
  type TableColumnsType,
} from "antd";
import {
  FieldTimeOutlined,
  CheckCircleOutlined,
  ClockCircleOutlined,
  CloseCircleOutlined,
  DesktopOutlined,
  MobileOutlined,
  SendOutlined,
  UsergroupAddOutlined,
  WarningOutlined,
} from "@ant-design/icons";
import {
  AdminEmptyState,
  AdminMobileList,
  AdminPageHeader,
  AdminStatusBadge,
} from "@/components/admin/ui";
import { getApiErrorMessage } from "@/libs/api";
import { useLanguage } from "@/contexts/LanguageContext";
import { useSiteSettings } from "@/services/settingsService";
import {
  applyBroadcastJobSocketMessage,
  cancelBroadcast,
  parseBroadcastJobResult,
  useBroadcastDetail,
  type BroadcastJobSocketMessage,
  type BroadcastRecipientInput,
} from "@/services/broadcastService";
import { useBroadcastJobSocket } from "@/hooks/useBroadcastJobSocket";
import { ACTION_BITS, hasPermission } from "../../_layout/permissions";
import { useCurrentAdminAccess } from "../../_layout/useAdminAccess";

import {
  CampaignHeader, CampaignMetrics, processedPercent,
} from "@/components/admin/broadcast/CampaignOverview";
import styles from "@/components/admin/broadcast/campaign.module.css";

function formatDate(value: string | undefined, english: boolean) {
  if (!value) return "—";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "—";
  return new Intl.DateTimeFormat(english ? "en-US" : "vi-VN", {
    dateStyle: "medium",
    timeStyle: "medium",
  }).format(date);
}

const MOBILE_PAGE_SIZE = 20;

export default function BroadcastDetailPage() {
  const params = useParams<{ id: string }>();
  const id = String(params?.id ?? "");
  const access = useCurrentAdminAccess();
  const { locale } = useLanguage();
  const { siteName } = useSiteSettings();
  const english = locale === "en";
  const text = (vi: string, en: string) => (english ? en : vi);
  const canCreate = hasPermission(access, "notifications", ACTION_BITS.update);
  const { message, modal } = App.useApp();
  const [previewDevice, setPreviewDevice] = useState<"desktop" | "mobile">(
    "desktop",
  );
  const [recipientSearch, setRecipientSearch] = useState("");
  const [mobilePage, setMobilePage] = useState(1);
  const [realtimeUpdate, setRealtimeUpdate] =
    useState<BroadcastJobSocketMessage>();

  const { data, error, isLoading, isValidating, mutate } =
    useBroadcastDetail(id);
  const handleSocketMessage = useCallback(
    (socketMessage: BroadcastJobSocketMessage) => {
      if (
        socketMessage.type === "broadcast-job-changed" &&
        socketMessage.jobId === id
      ) {
        setRealtimeUpdate(socketMessage);
      }
    },
    [id],
  );
  useBroadcastJobSocket(id ? [id] : [], handleSocketMessage);

  const broadcast =
    data?.broadcast && realtimeUpdate
      ? applyBroadcastJobSocketMessage(data.broadcast, realtimeUpdate)
      : data?.broadcast;
  const result = useMemo(
    () => parseBroadcastJobResult(broadcast?.resultJson),
    [broadcast?.resultJson],
  );

  const isTelegram = broadcast?.channel === "telegram";


  const recipientsList = data?.recipients;
  const filteredRecipients = useMemo(() => {
    if (!recipientsList) return [];
    if (!recipientSearch.trim()) return recipientsList;
    const q = recipientSearch.toLowerCase();
    return recipientsList.filter(
      (r) =>
        r.address.toLowerCase().includes(q) ||
        (r.displayName && r.displayName.toLowerCase().includes(q)),
    );
  }, [recipientsList, recipientSearch]);

  const mobileTotalPages = Math.max(
    1,
    Math.ceil(filteredRecipients.length / MOBILE_PAGE_SIZE),
  );
  const safeMobilePage = Math.min(mobilePage, mobileTotalPages);
  const mobilePagedRecipients = useMemo(() => {
    const start = (safeMobilePage - 1) * MOBILE_PAGE_SIZE;
    return filteredRecipients.slice(start, start + MOBILE_PAGE_SIZE);
  }, [filteredRecipients, safeMobilePage]);

  const recipientColumns: TableColumnsType<BroadcastRecipientInput> = [
    {
      title: isTelegram
        ? text("Tài khoản Telegram", "Telegram chat")
        : text("Email người nhận", "Recipient email"),
      dataIndex: "address",
      key: "address",
      render: (value: string) => (
        <div className="flex items-center gap-1.5 font-medium text-[var(--foreground)]">
          <span>{value}</span>
          <Typography.Text
            copyable={{ text: value }}
            className="!text-[var(--text-secondary)]"
          />
        </div>
      ),
    },
    {
      title: text("Tên hiển thị", "Display name"),
      dataIndex: "displayName",
      key: "displayName",
      render: (value?: string) =>
        value ? (
          <span className="text-[var(--foreground)] font-medium">{value}</span>
        ) : (
          <span className="text-[var(--text-secondary)] italic">
            {text("Mặc định", "Default")}
          </span>
        ),
    },
    {
      title: text("Nguồn người nhận", "Recipient source"),
      dataIndex: "subscriberId",
      key: "subscriberId",
      width: 180,
      render: (value: number) =>
        value > 0 ? (
          <AdminStatusBadge
            tone="success"
            label={text(`Người đăng ký #${value}`, `Subscriber #${value}`)}
          />
        ) : (
          <AdminStatusBadge
            tone="neutral"
            label={text("Nhập trực tiếp", "Entered manually")}
          />
        ),
    },
  ];

  if (error) {
    return (
      <div className="space-y-4">
        <AdminPageHeader
          title={text(
            `Chi tiết chiến dịch #${id}`,
            `Campaign Details #${id}`,
          )}
          backHref="/admin/broadcasts"
          backLabel={text("Quay lại danh sách", "Back to list")}
        />
        <Alert
          showIcon
          type="error"
          title={text(
            "Không thể tải thông tin chiến dịch",
            "Unable to load campaign details",
          )}
          description={getApiErrorMessage(error)}
          action={
            <Button size="small" onClick={() => void mutate()}>
              {text("Thử lại", "Retry")}
            </Button>
          }
        />
      </div>
    );
  }

  if (isLoading || !broadcast || !data) {
    return (
      <div className="space-y-4">
        <div className="h-10 w-64 rounded-lg bg-[var(--surface-muted)]" />
        <Card
          loading
          className="min-h-72 rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-card)]"
        />
      </div>
    );
  }

  const askToCancel = () => {
    modal.confirm({
      title: text("Hủy lịch gửi chiến dịch này?", "Cancel this scheduled campaign?"),
      content: text(
        `Không tin nào được gửi tới ${broadcast.recipientCount} người nhận. Bạn không thể mở lại chiến dịch đã hủy.`,
        `Nothing is sent to the ${broadcast.recipientCount} recipients. A cancelled campaign cannot be started again.`,
      ),
      okText: text("Hủy lịch gửi", "Cancel campaign"),
      cancelText: text("Giữ lịch gửi", "Keep it"),
      okButtonProps: { danger: true },
      onOk: async () => {
        try {
          await cancelBroadcast(id);
          message.success(text("Đã hủy lịch gửi.", "The campaign was cancelled."));
        } catch {
          message.error(text(
            "Không hủy được. Có thể chiến dịch đã bắt đầu gửi.",
            "Could not cancel. Sending may have started already.",
          ));
        }
        setRealtimeUpdate(undefined);
        await mutate().catch(() => undefined);
      },
    });
  };

  const progress = processedPercent(broadcast);
  const facts = [
    [text("Người tạo", "Created by"), broadcast.requestedByName || `Admin #${broadcast.requestedBy}`],
    [text("Ngày tạo", "Created"), formatDate(broadcast.createdAt, english)],
    [text("Lịch gửi", "Schedule"), broadcast.scheduledAt
      ? formatDate(broadcast.scheduledAt, english) : text("Gửi ngay", "Immediate")],
    [text("Bắt đầu", "Started"), formatDate(broadcast.startedAt, english)],
    [text("Kết thúc", "Finished"), formatDate(broadcast.completedAt, english)],
    [text("Lượt xử lý", "Attempts"), broadcast.attempts],
  ] as const;

  return (
    <div className="space-y-4 w-full max-w-full">
      <CampaignHeader
        id={id}
        job={broadcast}
        canCreate={canCreate}
        busy={isValidating}
        refresh={() => void mutate()}
      />

      {/* Status Alerts */}
      {broadcast.status === "Failed" && (
        <Alert
          showIcon
          type="error"
          title={text(
            "Chiến dịch gặp sự cố khi gửi",
            "Campaign delivery failed",
          )}
          description={
            broadcast.error ||
            text(
              "Không thể gửi tin nhắn lúc này. Vui lòng thử lại sau.",
              "Unable to send messages right now. Please try again later.",
            )
          }
          className="rounded-xl"
        />
      )}
      {broadcast.status === "Pending" && broadcast.scheduledAt && (
        <Alert
          showIcon
          type="info"
          icon={<ClockCircleOutlined />}
          title={text("Chiến dịch đã hẹn giờ gửi", "Campaign scheduled")}
          description={text(
            `Tin nhắn sẽ tự động bắt đầu gửi vào lúc ${formatDate(broadcast.scheduledAt, english)}.`,
            `Messages will automatically start sending at ${formatDate(broadcast.scheduledAt, english)}.`,
          )}
          action={canCreate && (
            <Button danger onClick={askToCancel}>{text("Hủy lịch gửi", "Cancel campaign")}</Button>
          )}
          className="rounded-xl"
        />
      )}
      {broadcast.status === "Cancelled" && (
        <Alert
          showIcon
          type="warning"
          title={text("Chiến dịch đã bị hủy", "Campaign cancelled")}
          description={text("Không có tin nhắn nào được gửi.", "No message was sent.")}
          className="rounded-xl"
        />
      )}
      {broadcast.status === "Completed" && result && result.failed > 0 && (
        <Alert
          showIcon
          type="warning"
          icon={<WarningOutlined />}
          title={text(
            "Chiến dịch hoàn tất một phần",
            "Campaign partially completed",
          )}
          description={text(
            `Hệ thống chưa tiếp nhận được tin cho ${result.failed} người nhận.`,
            `Messages for ${result.failed} recipients could not be queued.`,
          )}
          className="rounded-xl"
        />
      )}

      <CampaignMetrics
        items={[
          { label: text("Người nhận", "Recipients"), value: broadcast.recipientCount, icon: <UsergroupAddOutlined />, tone: "blue" },
          { label: text("Đã tiếp nhận", "Queued"), value: broadcast.succeeded, icon: <CheckCircleOutlined /> },
          { label: text("Lỗi tiếp nhận", "Queue failures"), value: broadcast.failed, icon: <CloseCircleOutlined />, tone: "red" },
          {
            label: text("Đã xử lý", "Processed"),
            icon: <FieldTimeOutlined />,
            value: `${progress}%`,
            percent: progress,
            tone: broadcast.status === "Failed" ? "red" : "green",
          },
        ]}
      />

      <div className={styles.split}>
        <section className={styles.panel}>
          <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
            <h2 className={styles.panelTitle}>
              {text("Nội dung", "Content")} {isTelegram ? "Telegram" : "Email"}
            </h2>
            {!isTelegram && (
              <Segmented<"desktop" | "mobile">
                aria-label={text("Thiết bị xem trước", "Preview device")}
                value={previewDevice}
                onChange={setPreviewDevice}
                options={[
                  { value: "desktop", icon: <DesktopOutlined />, label: text("Máy tính", "Desktop") },
                  { value: "mobile", icon: <MobileOutlined />, label: text("Điện thoại", "Mobile") },
                ]}
              />
            )}
          </div>
          {isTelegram ? (
            <div className="rounded-xl border border-sky-200/70 bg-sky-50/40 p-4 dark:border-sky-900/50 dark:bg-sky-950/20">
              <div className="max-w-lg mx-auto rounded-xl bg-[var(--surface-card)] p-4 border border-[var(--border-subtle)]">
                <div className="flex items-center gap-2 pb-2 mb-2 border-b border-[var(--border-subtle)]">
                  <div className="w-6 h-6 rounded-full bg-sky-600 text-white flex items-center justify-center text-[10px]">
                    <SendOutlined />
                  </div>
                  <div className="font-semibold text-xs text-[var(--foreground)]">
                    {siteName} Bot
                  </div>
                </div>
                <div className="font-semibold text-xs text-[var(--foreground)] mb-2">
                  {broadcast.subject}
                </div>
                <pre className="m-0 whitespace-pre-wrap break-words font-sans text-sm leading-relaxed text-[var(--text-secondary)]">
                  {data.content}
                </pre>
              </div>
            </div>
          ) : (
            <Tabs
              defaultActiveKey="preview"
              items={[
                {
                  key: "preview",
                  label: text("Xem trước", "Visual preview"),
                  children: (
                    <div className="flex justify-center bg-[var(--surface-muted)] p-2 sm:p-4 rounded-xl border border-[var(--border-subtle)]">
                      <div
                        className={`transition-all duration-150 ${
                          previewDevice === "mobile"
                            ? "w-[375px] max-w-full rounded-xl border-4 border-slate-700 overflow-hidden bg-white"
                            : "w-full"
                        }`}
                      >
                        <iframe
                          title={`Broadcast ${broadcast.id} preview`}
                          srcDoc={data.content}
                          sandbox=""
                          referrerPolicy="no-referrer"
                          className="block h-[clamp(320px,48vh,560px)] w-full rounded-lg bg-white"
                        />
                      </div>
                    </div>
                  ),
                },
                {
                  key: "source",
                  label: text("Mã nguồn HTML", "HTML source"),
                  children: (
                    <div className="rounded-xl border border-[var(--border-subtle)] overflow-hidden">
                      <Input.TextArea
                        value={data.content}
                        readOnly
                        autoSize={{ minRows: 16, maxRows: 30 }}
                        className="!font-mono text-xs !bg-[var(--surface-muted)] !text-[var(--foreground)] !border-0"
                      />
                    </div>
                  ),
                },
              ]}
            />
          )}
        </section>
        <aside className={styles.panel}>
          <h2 className={styles.panelTitle}>
            <ClockCircleOutlined className="text-primary-ink" />
            {text("Thông tin chiến dịch", "Campaign details")}
          </h2>
          <dl className={styles.facts}>
            {facts.map(([label, value]) => (
              <div key={label}>
                <dt>{label}</dt>
                <dd>{value}</dd>
              </div>
            ))}
          </dl>
        </aside>
      </div>

      {/* Recipients Table + Mobile Cards */}
      <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-card)] overflow-hidden">
        <div className="p-4 flex flex-col sm:flex-row sm:items-center justify-between gap-2 border-b border-[var(--border-subtle)]">
          <div className="flex items-center gap-2">
            <h2 className={styles.panelTitle}>
              {text("Danh sách người nhận", "Recipients")}
            </h2>
            <span className="inline-flex items-center rounded-md border border-[var(--border-subtle)] bg-[var(--surface-muted)] px-2 py-0.5 text-[11px] font-medium text-[var(--foreground)] tabular-nums">
              {(data.recipients ?? []).length}{" "}
              {isTelegram ? "Telegram" : "email"}
            </span>
          </div>

          <Input
            allowClear
            aria-label={text("Tìm người nhận", "Search recipients")}
            placeholder={text(
              "Tìm trong danh sách người nhận...",
              "Search recipients...",
            )}
            value={recipientSearch}
            onChange={(e) => {
              setRecipientSearch(e.target.value);
              setMobilePage(1);
            }}
            className="!rounded-lg !border-[var(--border-subtle)] w-full sm:!w-72"
          />
        </div>

        <div className="hidden md:block">
          <Table<BroadcastRecipientInput>
            rowKey={(record) => `${record.subscriberId}-${record.address}`}
            columns={recipientColumns}
            dataSource={filteredRecipients}
            size="middle"
            pagination={{
              defaultPageSize: 20,
              showSizeChanger: true,
              pageSizeOptions: [20, 50, 100],
            }}
            scroll={{ x: 600 }}
          />
        </div>

        <div className="md:hidden">
          <AdminMobileList<BroadcastRecipientInput>
            dataSource={mobilePagedRecipients}
            rowKey={(record) => `${record.subscriberId}-${record.address}`}
            emptyState={
              <AdminEmptyState
                title={text(
                  "Không có người nhận phù hợp",
                  "No matching recipients",
                )}
              />
            }
            renderMobileCard={(record) => (
              <div className="space-y-1.5">
                <div className="flex items-start justify-between gap-2">
                  <div className="min-w-0 flex-1">
                    <div className="font-semibold text-[13px] text-[var(--foreground)] break-all">
                      {record.address}
                    </div>
                    <div className="text-xs text-[var(--text-secondary)]">
                      {record.displayName || text("Mặc định", "Default")}
                    </div>
                  </div>
                  <AdminStatusBadge
                    tone={record.subscriberId > 0 ? "success" : "neutral"}
                    label={
                      record.subscriberId > 0
                        ? text(
                            `Người đăng ký #${record.subscriberId}`,
                            `Subscriber #${record.subscriberId}`,
                          )
                        : text("Nhập trực tiếp", "Entered manually")
                    }
                  />
                </div>
              </div>
            )}
          />
          {mobileTotalPages > 1 && (
            <div className="flex items-center justify-between gap-2 px-3.5 py-2.5 border-t border-[var(--border-subtle)] bg-[var(--surface-muted)] text-xs text-[var(--text-secondary)] tabular-nums">
              <span>
                {safeMobilePage} / {mobileTotalPages}
              </span>
              <div className="flex items-center gap-1.5">
                <Button
                  size="small"
                  disabled={safeMobilePage <= 1}
                  onClick={() => setMobilePage((p) => Math.max(1, p - 1))}
                  className="!min-h-[36px] !rounded-lg text-xs"
                >
                  {text("Trước", "Prev")}
                </Button>
                <Button
                  size="small"
                  disabled={safeMobilePage >= mobileTotalPages}
                  onClick={() =>
                    setMobilePage((p) => Math.min(mobileTotalPages, p + 1))
                  }
                  className="!min-h-[36px] !rounded-lg text-xs"
                >
                  {text("Sau", "Next")}
                </Button>
              </div>
            </div>
          )}
        </div>
      </div>

      {/* Failure List Card */}
      {result && result.failures.length > 0 && (
        <div className="rounded-xl border border-rose-200 dark:border-rose-900/60 bg-[var(--surface-card)] overflow-hidden">
          <div className="p-4 flex items-center justify-between border-b border-rose-100 dark:border-rose-950">
            <div className="flex items-center gap-2">
              <CloseCircleOutlined className="text-rose-500 text-sm" />
              <h2 className="text-xs font-semibold uppercase tracking-wider text-rose-700 dark:text-rose-400 m-0 tabular-nums">
                {text(
                  `Địa Chỉ Gặp Lỗi Gửi (${result.failures.length})`,
                  `Failed Recipients (${result.failures.length})`,
                )}
              </h2>
            </div>
          </div>

          <div className="hidden md:block">
            <Table
              rowKey="address"
              dataSource={result.failures}
              pagination={false}
              size="small"
              columns={[
                {
                  title: isTelegram
                    ? text("Tài khoản Telegram", "Telegram chat")
                    : text("Địa chỉ email", "Email address"),
                  dataIndex: "address",
                  key: "address",
                  render: (val: string) => (
                    <span className="font-mono text-xs font-semibold">
                      {val}
                    </span>
                  ),
                },
                {
                  title: text("Chi tiết lỗi", "Error details"),
                  dataIndex: "error",
                  key: "error",
                  render: (val: string) => (
                    <span className="text-xs text-rose-600 dark:text-rose-400">
                      {val}
                    </span>
                  ),
                },
              ]}
            />
          </div>

          <div className="md:hidden">
            <AdminMobileList
              dataSource={result.failures}
              rowKey="address"
              renderMobileCard={(failure) => (
                <div className="space-y-1">
                  <div className="font-mono text-xs font-semibold text-[var(--foreground)] break-all">
                    {failure.address}
                  </div>
                  <div className="text-xs text-rose-600 dark:text-rose-400">
                    {failure.error}
                  </div>
                </div>
              )}
            />
          </div>
        </div>
      )}
    </div>
  );
}
