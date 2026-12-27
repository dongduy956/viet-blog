"use client";

import { useLanguage } from "@/contexts/LanguageContext";
import { useState } from "react";
import {
  Alert,
  App,
  Button,
  Popconfirm,
  Spin,
  Tag,
} from "antd";
import {
  CheckCircleOutlined,
  CopyOutlined,
  DisconnectOutlined,
  LinkOutlined,
  ReloadOutlined,
  SendOutlined,
} from "@ant-design/icons";
import { getApiErrorMessage, type TelegramConnectToken } from "@/libs/api";
import {
  disconnectTelegram,
  generateTelegramConnectToken,
  normalizeTelegramAccount,
  useTelegramAccount,
} from "@/services/notificationService";

interface TelegramConnectionCardProps {
  className?: string;
  onAccountChanged?: () => void | Promise<void>;
}

function formatDate(value: string | undefined, locale: string) {
  if (!value) return "—";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "—";
  return new Intl.DateTimeFormat(locale === "en" ? "en-US" : "vi-VN", {
    dateStyle: "short",
    timeStyle: "short",
  }).format(date);
}

export function TelegramConnectionCard({
  className = "",
  onAccountChanged,
}: TelegramConnectionCardProps) {
  const { locale } = useLanguage();
  const text = (vi: string, en: string) => locale === "en" ? en : vi;
  const { message } = App.useApp();
  const [challenge, setChallenge] = useState<TelegramConnectToken>();
  const [generating, setGenerating] = useState(false);
  const [disconnecting, setDisconnecting] = useState(false);

  const account = useTelegramAccount({
    refreshInterval: (latest) =>
      challenge && !normalizeTelegramAccount(latest).isConnected ? 3_000 : 0,
    revalidateOnFocus: true,
    onSuccess: (latest) => {
      if (!challenge || !normalizeTelegramAccount(latest).isConnected) return;
      setChallenge(undefined);
      message.success(text("Đã kết nối tài khoản Telegram thành công.", "Telegram connected successfully."));
      void onAccountChanged?.();
    },
  });

  const createConnection = async () => {
    setGenerating(true);
    try {
      const nextChallenge = await generateTelegramConnectToken();
      if (!nextChallenge.connectUrl) {
        throw new Error(text("Hệ thống không trả về liên kết Telegram bot.", "No Telegram bot link was returned."));
      }
      setChallenge(nextChallenge);
    } catch (error) {
      message.error(getApiErrorMessage(error, text("Không thể tạo liên kết Telegram.", "Unable to create a Telegram link.")));
    } finally {
      setGenerating(false);
    }
  };

  const handleDisconnect = async () => {
    setDisconnecting(true);
    try {
      await disconnectTelegram();
      setChallenge(undefined);
      await account.mutate();
      await onAccountChanged?.();
      message.success(text("Đã ngắt kết nối Telegram.", "Telegram disconnected."));
    } catch (error) {
      message.error(getApiErrorMessage(error, text("Không thể ngắt kết nối Telegram.", "Unable to disconnect Telegram.")));
    } finally {
      setDisconnecting(false);
    }
  };

  const handleCopy = async (value: string, label: string) => {
    try {
      await navigator.clipboard.writeText(value);
      message.success(text(`Đã sao chép ${label}`, `Copied ${label}`));
    } catch {
      message.error(text("Không thể sao chép", "Unable to copy"));
    }
  };

  const connected = account.data?.isConnected === true;
  const accountName = account.data?.telegramUsername
    ? `@${account.data.telegramUsername}`
    : account.data?.firstName || text("Tài khoản Telegram", "Telegram account");

  return (
    <section
      className={`rounded-xl border border-(--border-subtle) bg-(--surface-card) p-4 shadow-2xs min-w-0 break-words transition-all ${className}`}
    >
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
        <div className="flex items-start gap-3 min-w-0">
          <div className="w-9 h-9 rounded-lg bg-sky-50 dark:bg-sky-950/60 text-sky-600 dark:text-sky-400 flex items-center justify-center shrink-0">
            <SendOutlined className="text-base" />
          </div>
          <div className="min-w-0">
            <div className="flex flex-wrap items-center gap-2">
              <h2 className="text-sm font-bold text-slate-900 dark:text-slate-100 m-0">{text("Kết nối với bot Telegram", "Connect Telegram bot")}</h2>
              {connected ? (
                <Tag className="!rounded-md font-semibold text-xs !border-0 bg-emerald-50 dark:bg-emerald-950/50 text-[#2d6a4f] dark:text-emerald-400 flex items-center gap-1 !m-0">
                  <CheckCircleOutlined />{text("Đã kết nối", "Connected")}</Tag>
              ) : (
                <Tag className="!rounded-md text-xs font-medium !border-0 bg-slate-100 dark:bg-slate-800 text-slate-500 dark:text-slate-400 !m-0">{text("Chưa kết nối", "Not connected")}</Tag>
              )}
            </div>
            <p className="text-[13px] text-slate-500 dark:text-slate-400 mt-0.5 m-0 leading-relaxed">{text("Liên kết tài khoản của bạn với Telegram để nhận thông báo bài viết mới và tin nhắn trực tiếp.", "Connect your account with Telegram to receive new article updates and direct messages.")}</p>
          </div>
        </div>

        {account.isLoading ? (
          <Spin size="small" />
        ) : connected ? (
          <div className="flex flex-wrap items-center gap-2.5 sm:justify-end shrink-0">
            <div className="text-left sm:text-right">
              <div className="flex items-center gap-1 text-xs font-semibold text-slate-800 dark:text-slate-200">
                <span>{accountName}</span>
                {account.data?.telegramUsername && (
                  <button
                    type="button"
                    onClick={() => handleCopy(`@${account.data?.telegramUsername}`, "username")}
                    className="text-slate-400 hover:text-sky-600 dark:hover:text-sky-400 p-0.5"
                    title={text("Sao chép username", "Copy username")}
                  >
                    <CopyOutlined className="text-xs" />
                  </button>
                )}
              </div>
              <div className="text-xs text-slate-400">
                {text("Mã liên kết:", "Linked ID:")} {account.data?.telegramUserId}
              </div>
            </div>
            <Popconfirm
              title={text("Ngắt kết nối Telegram?", "Disconnect Telegram?")}
              description={text("Tài khoản sẽ ngừng nhận thông báo cho đến khi bạn kết nối lại.", "Notifications will stop until you reconnect.")}
              okText={text("Ngắt kết nối", "Disconnect")}
              cancelText={text("Hủy", "Cancel")}
              okButtonProps={{ danger: true }}
              onConfirm={handleDisconnect}
            >
              <Button
                danger
                size="small"
                icon={<DisconnectOutlined className="text-xs" />}
                loading={disconnecting}
                className="!rounded-lg text-xs min-h-10!"
              >{text("Ngắt kết nối", "Disconnect")}</Button>
            </Popconfirm>
          </div>
        ) : (
          <Button
            type="primary"
            icon={<LinkOutlined className="text-xs" />}
            loading={generating}
            onClick={createConnection}
            className="!bg-sky-600 hover:!bg-sky-700 !rounded-lg text-sm min-h-11! font-semibold text-white shadow-xs !border-0 shrink-0"
          >{text("Tạo liên kết Bot", "Create bot link")}</Button>
        )}
      </div>

      {account.error && (
        <Alert
          showIcon
          type="warning"
          className="mt-3 rounded-lg text-xs"
          title={text("Không thể kiểm tra trạng thái Telegram", "Unable to check Telegram status")}
          description={locale === "en" ? "Please retry in a moment." : getApiErrorMessage(account.error)}
          action={(
            <Button size="small" icon={<ReloadOutlined className="text-xs" />} onClick={() => account.mutate()}>{text("Thử lại", "Retry")}</Button>
          )}
        />
      )}

      {challenge && !connected && (
        <div className="mt-3.5 p-3.5 rounded-lg bg-sky-50/50 dark:bg-sky-950/20 border border-sky-100 dark:border-sky-900/40 animate-fade-in">
          <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2.5">
            <div>
              <div className="text-xs font-semibold text-sky-900 dark:text-sky-200">
                {text("Bước tiếp theo: Mở", "Next: Open")} @{challenge.botUsername || "bot"} {text("và nhấn Start (/start)", "and press Start (/start)")}
              </div>
              <div className="text-[13px] text-sky-700/80 dark:text-sky-400/80 mt-0.5">
                {text("Liên kết có hiệu lực đến", "Link expires at")} {formatDate(challenge.expiresAt, locale)}. {text("Hệ thống sẽ tự động xác nhận khi bạn kích hoạt.", "Connection is confirmed automatically after activation.")}
              </div>
            </div>
            <div className="flex flex-wrap items-center gap-2">
              <Button
                size="small"
                icon={<ReloadOutlined className="text-xs" />}
                onClick={() => account.mutate()}
                className="!rounded-lg text-xs min-h-10!"
              >{text("Kiểm tra lại", "Check again")}</Button>
              <Button
                type="primary"
                size="small"
                href={challenge.connectUrl}
                target="_blank"
                rel="noopener noreferrer"
                icon={<SendOutlined className="text-xs" />}
                className="!bg-sky-600 hover:!bg-sky-700 !rounded-lg text-xs min-h-10! font-medium !border-0 text-white"
              >{text("Mở ứng dụng Telegram", "Open Telegram")}</Button>
            </div>
          </div>
        </div>
      )}
    </section>
  );
}
