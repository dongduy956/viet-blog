"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { Alert, App, Button, Drawer, Select, Tooltip, type TableColumnsType } from "antd";
import {
  CopyOutlined, DeleteOutlined, LinkOutlined, MailOutlined, ReloadOutlined,
  SendOutlined, StopOutlined, UserOutlined,
} from "@ant-design/icons";
import { CommunicationHubNav } from "@/components/admin/CommunicationHubNav";
import { SubscriptionExportButton } from "@/components/admin/SubscriptionExportButton";
import {
  AdminBulkBar, AdminDataSurface, AdminEmptyState, AdminFilterBar,
  AdminPageHeader, AdminStatusBadge, type AdminFilterChip,
} from "@/components/admin/ui";
import { TelegramConnectionCard } from "@/components/telegram/TelegramConnectionCard";
import { useLanguage } from "@/contexts/LanguageContext";
import { getApiErrorMessage, type SubscriberProfile, type TelegramSubscriberProfile } from "@/libs/api";
import {
  useDeactivateNewsletterSubscription, useDeactivateTelegramSubscription,
  useDeleteNewsletterSubscription, useDeleteTelegramSubscription,
  useDeleteManyNewsletterSubscriptions, useDeleteManyTelegramSubscriptions,
  useNewsletterSubscriptions, useTelegramSubscriptions,
} from "@/services/notificationService";
import type { SubscriptionExportKind } from "@/services/subscriptionExport";
import { ACTION_BITS, hasPermission } from "../_layout/permissions";
import { useCurrentAdminAccess } from "../_layout/useAdminAccess";
import { audiencePaths } from "../_layout/audience";
import styles from "./subscribers.module.css";

type Subscriber = SubscriberProfile | TelegramSubscriberProfile;
type Status = "all" | "active" | "inactive";

function contact(row: Subscriber) {
  if ("email" in row) return row.email;
  return [row.firstName, row.lastName].filter(Boolean).join(" ").trim()
    || (row.telegramUsername ? "@" + row.telegramUsername : "Telegram " + row.telegramUserId);
}

export function Subscribers({ kind }: { kind: SubscriptionExportKind }) {
  const telegram = kind === "telegram";
  const { message, modal } = App.useApp();
  const { locale, dict } = useLanguage();
  const vi = locale === "vi";
  const access = useCurrentAdminAccess();
  const read = hasPermission(access, "notifications", ACTION_BITS.read);
  const update = hasPermission(access, "notifications", ACTION_BITS.update);
  const canDelete = hasPermission(access, "notifications", ACTION_BITS.delete);
  const [input, setInput] = useState("");
  const [search, setSearch] = useState("");
  const [status, setStatus] = useState<Status>("all");
  const [history, setHistory] = useState<string[]>([]);
  const [selection, setSelection] = useState<number[]>([]);
  const [busy, setBusy] = useState(false);
  const [accountOpen, setAccountOpen] = useState(false);
  const unit = vi ? "đăng ký" : "subscriptions";
  const subscribed = vi ? "Ngày đăng ký" : "Subscribed";
  const stopped = vi ? "Ngày ngừng nhận" : "Unsubscribed";
  const labels = {
    all: vi ? "Tất cả trạng thái" : "All statuses",
    active: vi ? "Đang nhận tin" : "Subscribed",
    inactive: vi ? "Đã ngừng nhận" : "Unsubscribed",
  };
  const deactivateLabel = vi ? "Ngừng gửi" : "Deactivate";

  function resetPage() {
    setHistory([]);
    setSelection([]);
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

  const params = {
    after: history.at(-1),
    limit: 50,
    search: search || undefined,
    isActive: status === "all" ? undefined : status === "active",
  };
  const emailQuery = useNewsletterSubscriptions(params, undefined, read && !telegram);
  const telegramQuery = useTelegramSubscriptions(params, undefined, read && telegram);
  const { data, error, isLoading, isValidating, mutate } = telegram ? telegramQuery : emailQuery;
  const deactivateEmail = useDeactivateNewsletterSubscription();
  const deactivateTelegram = useDeactivateTelegramSubscription();
  const deleteEmail = useDeleteNewsletterSubscription();
  const deleteTelegram = useDeleteTelegramSubscription();
  const batchEmail = useDeleteManyNewsletterSubscriptions();
  const batchTelegram = useDeleteManyTelegramSubscriptions();
  const rows: Subscriber[] = data?.subscribers ?? [];
  const active = rows.filter((row) => row.isActive).length;
  const linked = rows.filter((row) => "userId" in row && row.userId > 0).length;
  const selected = rows.filter((row) => selection.includes(row.id));
  const dateFormat = new Intl.DateTimeFormat(vi ? "vi-VN" : "en-GB", {
    dateStyle: "short", timeStyle: "short",
  });
  function date(value: string) {
    return value && Number.isFinite(Date.parse(value)) ? dateFormat.format(new Date(value)) : "—";
  }

  function resetSearch() {
    setInput("");
    setSearch("");
    resetPage();
  }

  function resetFilters() {
    setStatus("all");
    resetSearch();
  }

  const chips: AdminFilterChip[] = [];
  if (search) chips.push({ key: "search", label: search, onRemove: resetSearch });
  if (status !== "all") chips.push({
    key: "status", label: labels[status], onRemove: () => { setStatus("all"); resetPage(); },
  });

  async function copy(value: string) {
    try {
      await navigator.clipboard.writeText(value);
      message.success(vi ? "Đã sao chép." : "Copied.");
    } catch {
      message.error(vi ? "Không thể sao chép. Hãy kiểm tra quyền truy cập bộ nhớ tạm." : "Check clipboard permissions and try again.");
    }
  }

  function confirmAction(action: "deactivate" | "delete", row?: Subscriber) {
    const pause = action === "deactivate";
    if (busy || (pause ? !update || !row?.isActive : !canDelete)) return;
    const targets = row ? [row] : selected;
    if (!targets.length) return;
    const channel = telegram ? "Telegram" : "email";
    modal.confirm({
      centered: true,
      title: pause
        ? (vi ? `Ngừng gửi qua ${channel}?` : `Stop sending via ${channel}?`)
        : (vi ? `Xóa ${targets.length} đăng ký ${channel}?` : `Delete selected ${channel} subscriptions?`),
      content: (
        <div className="space-y-2 wrap-anywhere">
          <strong>{targets.slice(0, 3).map(contact).join(", ")}{targets.length > 3 && "…"}</strong>
          <p>{pause
            ? (vi ? "Độc giả sẽ ngừng nhận tin cho đến khi đăng ký lại." : "This reader will stop receiving messages until they subscribe again.")
            : (vi ? "Bạn không thể hoàn tác thao tác này." : "This action cannot be undone.")}</p>
        </div>
      ),
      okText: pause ? deactivateLabel : dict.common.delete,
      okButtonProps: { danger: !pause },
      cancelText: dict.common.cancel,
      focusable: { autoFocusButton: "cancel" },
      async onOk() {
        setBusy(true);
        try {
          let removed = 1;
          if (pause && row) {
            await (telegram ? deactivateTelegram : deactivateEmail).trigger(row.id);
            if (status !== "active") removed = 0;
            message.success(vi ? "Đã ngừng gửi tin." : "Subscription deactivated.");
          } else if (row) {
            await (telegram ? deleteTelegram : deleteEmail).trigger(row.id);
            message.success(vi ? "Đã xóa đăng ký." : "Subscription deleted.");
          } else {
            const result = await (telegram ? batchTelegram : batchEmail).trigger(targets.map(item => item.id));
            removed = Number(result.deletedCount);
            message.success(vi ? `Đã xóa ${removed} đăng ký.` : `Deleted ${removed} subscriptions.`);
          }
          setSelection(ids => row ? ids.filter(id => id !== row.id) : []);
          if (removed >= rows.length && history.length) setHistory(history.slice(0, -1));
          else await mutate();
        } catch (err) {
          message.error(getApiErrorMessage(err, dict.common.errorOccurred));
        } finally {
          setBusy(false);
        }
      },
    });
  }

  function identity(row: Subscriber) {
    const name = contact(row);
    const isChat = "telegramUserId" in row;
    const copyValue = isChat ? String(row.telegramUserId) : row.email;
    const copyLabel = isChat ? (vi ? "Sao chép ID Telegram" : "Copy Telegram ID") : (vi ? "Sao chép email" : "Copy email");
    return (
      <div className={styles.identity}>
        <span className={styles.avatar} data-channel={kind} aria-hidden="true">
          {isChat ? <SendOutlined /> : name.charAt(0).toUpperCase()}
        </span>
        <div className="min-w-0">
          <strong title={name}>{name}</strong>
          <div className={styles.metadata}>
            {isChat && row.telegramUsername && (
              <a href={`https://t.me/${encodeURIComponent(row.telegramUsername)}`} target="_blank" rel="noopener noreferrer">
                @{row.telegramUsername} <LinkOutlined />
              </a>
            )}
            <span>{isChat ? `ID ${copyValue}` : `#${row.id}`}</span>
          </div>
        </div>
        <Tooltip title={copyLabel}>
          <Button type="text" aria-label={`${copyLabel} · ${name}`} icon={<CopyOutlined />} onClick={() => void copy(copyValue)} />
        </Tooltip>
      </div>
    );
  }

  function badge(row: Subscriber) {
    return <AdminStatusBadge tone={row.isActive ? "success" : "neutral"} label={row.isActive ? labels.active : labels.inactive} />;
  }

  function account(row: Subscriber) {
    if (!("userId" in row)) return null;
    return row.userId > 0
      ? <span className="font-medium text-primary-ink"><UserOutlined /> #{row.userId}</span>
      : <span className="text-text-secondary">{vi ? "Chưa liên kết" : "Not linked"}</span>;
  }

  function actions(row: Subscriber) {
    if (!canDelete && !(update && row.isActive)) return null;
    return (
      <div className={styles.actions}>
        {update && row.isActive && (
          <Button icon={<StopOutlined />} disabled={busy} onClick={() => confirmAction("deactivate", row)}>
            {deactivateLabel}
          </Button>
        )}
        {canDelete && (
          <Tooltip title={dict.common.delete}>
            <Button type="text" danger icon={<DeleteOutlined />} disabled={busy}
              aria-label={`${dict.common.delete} · ${contact(row)}`} onClick={() => confirmAction("delete", row)} />
          </Tooltip>
        )}
      </div>
    );
  }

  const columns: TableColumnsType<Subscriber> = [
    {
      title: telegram ? (vi ? "Người nhận Telegram" : "Telegram recipient") : (vi ? "Địa chỉ email" : "Email address"),
      key: "contact",
      render: (_, row) => (
        <>
          {identity(row)}
          <div className={styles.compactDate}>
            {subscribed} · {date(row.subscribedAt)}
            {telegram && <> · {account(row)}</>}
          </div>
        </>
      ),
    },
    {
      title: dict.common.status, key: "status", width: 148,
      render: (_, row) => (
        <>
          {badge(row)}
          {row.unsubscribedAt && !row.isActive && <div className={styles.compactEnd}>{date(row.unsubscribedAt)}</div>}
        </>
      ),
    },
    {
      title: subscribed, key: "start", width: 156, responsive: ["lg"],
      render: (_, row) => <span className={styles.date}>{date(row.subscribedAt)}</span>,
    },
    {
      title: telegram ? (vi ? "Tài khoản web" : "Web account") : stopped,
      key: "end", width: 160, responsive: telegram ? ["lg"] : ["xl"],
      render: (_, row) => telegram ? account(row) : <span className={styles.date}>{date(row.unsubscribedAt)}</span>,
    },
  ];
  if (update || canDelete) columns.push({
    title: dict.adminComments.colActions, key: "actions", width: update ? (canDelete ? 200 : 154) : 100,
    align: "right", render: (_, row) => actions(row),
  });

  const empty = (
    <AdminEmptyState
      icon={telegram ? <SendOutlined /> : <MailOutlined />}
      title={chips.length ? dict.admin.noResults : vi ? "Chưa có đăng ký" : "No subscriptions yet"}
      action={chips.length ? <Button onClick={resetFilters}>{dict.admin.resetFilters}</Button> : undefined}
    />
  );

  return (
    <div className={styles.page} data-channel={kind}>
      <AdminPageHeader
        title={telegram ? (vi ? "Đăng ký Telegram" : "Telegram subscribers") : (vi ? "Đăng ký bản tin" : "Newsletter subscribers")}
        subtitle={telegram
          ? (vi ? "Quản lý người nhận tin qua bot và tài khoản đã liên kết." : "Manage bot subscriptions and linked accounts.")
          : (vi ? "Quản lý địa chỉ email và trạng thái nhận bản tin của độc giả." : "Manage readers’ email addresses and subscriptions.")}
        actions={
          <>
            {read && <SubscriptionExportButton kind={kind} filters={{ ...params, search: input.trim() }} />}
            <Button aria-label={dict.admin.refresh} icon={<ReloadOutlined />} loading={isValidating} onClick={() => void mutate()}>
              {dict.admin.refresh}
            </Button>
            {update && (
              <Link className={styles.compose} href={audiencePaths.newsletter + "/broadcast" + (telegram ? "?channel=telegram" : "")}>
                <SendOutlined /> {telegram ? (vi ? "Soạn tin Telegram" : "Compose Telegram") : (vi ? "Soạn email" : "Compose email")}
              </Link>
            )}
          </>
        }
      />
      <CommunicationHubNav activeKey={kind} canReadSubscribers={read}>
        <AdminFilterBar
          search={{
            value: input,
            onChange: setInput,
            placeholder: telegram
              ? (vi ? "Tìm tên, username hoặc ID Telegram…" : "Search name, username or Telegram ID…")
              : (vi ? "Tìm địa chỉ email…" : "Search email addresses…"),
          }}
          filters={
            <Select<Status>
              value={status}
              onChange={(value) => { setStatus(value); resetPage(); }}
              className={styles.status}
              aria-label={dict.common.status}
              options={Object.entries(labels).map(([value, label]) => ({ value, label }))}
            />
          }
          activeFilterChips={chips}
          onReset={resetFilters}
        />
      </CommunicationHubNav>

      <div className={styles.summary}>
        <div className={styles.stats}>
          <span>{vi ? "Trên trang này" : "On this page"}</span>
          <span><strong>{active}</strong> {vi ? "đang nhận tin" : "subscribed"}</span>
          <span><strong>{rows.length - active}</strong> {vi ? "đã ngừng" : "unsubscribed"}</span>
          {telegram && <span><strong>{linked}</strong> {vi ? "đã liên kết" : "linked"}</span>}
        </div>
        {telegram ? (
          <Button icon={<LinkOutlined />} onClick={() => setAccountOpen(true)}>
            {vi ? "Telegram của tôi" : "My Telegram"}
          </Button>
        ) : (
          <Button icon={<CopyOutlined />} disabled={!rows.length}
            onClick={() => void copy(rows.map(contact).join(", "))}>
            {vi ? "Sao chép email trên trang" : "Copy emails on this page"}
          </Button>
        )}
      </div>

      {canDelete && (
        <AdminBulkBar count={selected.length} itemLabel={unit} onClear={() => setSelection([])}
          actions={
            <Button danger className="min-h-10!" icon={<DeleteOutlined />} disabled={busy} onClick={() => confirmAction("delete")}>
              {dict.common.delete}
            </Button>
          }
        />
      )}

      {error && (
        <Alert showIcon type="error" title={dict.common.cannotLoadData}
          description={getApiErrorMessage(error, dict.common.errorOccurred)}
          action={<Button loading={isValidating} onClick={() => void mutate()}>{dict.common.retry}</Button>} />
      )}
      {(!error || data) && (
        <AdminDataSurface<Subscriber>
          dataSource={rows}
          columns={columns}
          rowKey="id"
          loading={isLoading}
          rowSelection={canDelete ? {
            selectedRowKeys: selected.map(row => row.id),
            onChange: (keys) => setSelection(keys.map(Number)),
            getCheckboxProps: (row) => ({
              disabled: busy, "aria-label": `${vi ? "Chọn" : "Select"} ${contact(row)}`,
            }),
          } : undefined}
          mobileEmpty={empty}
          tableLocale={{ emptyText: empty }}
          pagination={{
            hasPrev: history.length > 0,
            hasNext: !!data?.after,
            currentPage: history.length + 1,
            isLoading: isValidating || busy,
            count: rows.length,
            itemName: unit,
            onNext: () => {
              if (!data?.after) return;
              setHistory([...history, data.after]);
              setSelection([]);
            },
            onPrev: () => {
              setHistory(history.slice(0, -1));
              setSelection([]);
            },
          }}
          renderMobileCard={(row) => (
            <div className={styles.mobile}>
              {identity(row)}
              <div className="flex flex-wrap items-center justify-between gap-2">
                {badge(row)} {account(row)}
              </div>
              <span className={styles.date}>{subscribed} · {date(row.subscribedAt)}</span>
              {row.unsubscribedAt && !row.isActive && <span className={styles.date}>{stopped} · {date(row.unsubscribedAt)}</span>}
              {actions(row)}
            </div>
          )}
        />
      )}
      {telegram && (
        <Drawer rootClassName="admin-form-drawer" size="min(480px, 100vw)" open={accountOpen}
          onClose={() => setAccountOpen(false)} title={vi ? "Telegram của tôi" : "My Telegram"}>
          <TelegramConnectionCard onAccountChanged={async () => { await mutate(); }} />
        </Drawer>
      )}
    </div>
  );
}
