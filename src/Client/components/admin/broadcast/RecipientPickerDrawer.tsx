"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import { Alert, Button, Checkbox, Drawer, Input, Spin } from "antd";
import { SearchOutlined } from "@ant-design/icons";
import { CursorPagination } from "@/components/admin/CursorPagination";
import { AdminEmptyState, AdminStatusBadge } from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import {
  getApiErrorMessage,
  type SubscriberProfile,
  type TelegramSubscriberProfile,
} from "@/libs/api";
import type { BroadcastChannel } from "@/services/broadcastService";
import {
  useNewsletterSubscriptions,
  useTelegramSubscriptions,
} from "@/services/notificationService";
import {
  MAX_RECIPIENTS,
  normalizeRecipients,
  recipientKey,
  shouldBlockDrawerBulkActions,
  type KnownRecipient,
} from "./emailTemplates";

interface RecipientPickerDrawerProps {
  open: boolean;
  channel: BroadcastChannel;
  selectedRecipients: string[];
  knownRecipients: Record<string, KnownRecipient>;
  canReadSubscribers: boolean;
  onClose: () => void;
  onApply: (
    nextRecipients: string[],
    nextKnown: Record<string, KnownRecipient>,
  ) => void;
}

interface DrawerRow {
  address: string;
  key: string;
  primary: string;
  secondary?: string;
  subscriberId: number;
  displayName?: string;
  label: string;
}

function telegramDisplayName(subscriber: TelegramSubscriberProfile) {
  const fullName = [subscriber.firstName, subscriber.lastName]
    .filter(Boolean)
    .join(" ")
    .trim();
  return (
    fullName ||
    (subscriber.telegramUsername
      ? `@${subscriber.telegramUsername}`
      : `Telegram ${subscriber.telegramUserId}`)
  );
}

function formatDateShort(value: string | undefined, locale: string) {
  if (!value) return "";
  const parsed = new Date(value);
  if (Number.isNaN(parsed.getTime())) return "";
  return parsed.toLocaleDateString(locale === "en" ? "en-US" : "vi-VN");
}

function DrawerBody({
  channel,
  selectedRecipients,
  knownRecipients,
  canReadSubscribers,
  onClose,
  onApply,
}: Omit<RecipientPickerDrawerProps, "open">) {
  const { locale, dict } = useLanguage();
  const t = dict.broadcastCompose;
  const isTelegram = channel === "telegram";

  const [draftRecipients, setDraftRecipients] = useState<string[]>(() =>
    normalizeRecipients(selectedRecipients, channel),
  );
  const [draftKnown, setDraftKnown] = useState<Record<string, KnownRecipient>>(
    () => ({ ...knownRecipients }),
  );
  const [searchInput, setSearchInput] = useState("");
  const [debouncedSearch, setDebouncedSearch] = useState("");
  const [before, setBefore] = useState<string | undefined>();
  const [after, setAfter] = useState<string | undefined>();
  const [currentPage, setCurrentPage] = useState(1);
  const [limitWarning, setLimitWarning] = useState(false);

  const searchTimerRef = useRef<number | undefined>(undefined);
  useEffect(() => {
    return () => {
      if (searchTimerRef.current !== undefined) {
        window.clearTimeout(searchTimerRef.current);
      }
    };
  }, []);

  const handleSearchChange = (value: string) => {
    setSearchInput(value);
    setLimitWarning(false);

    if (searchTimerRef.current !== undefined) {
      window.clearTimeout(searchTimerRef.current);
    }
    searchTimerRef.current = window.setTimeout(() => {
      setBefore(undefined);
      setAfter(undefined);
      setCurrentPage(1);
      setDebouncedSearch(value.trim());
    }, 300);
  };

  const queryParams = useMemo(
    () => ({
      before,
      after,
      limit: 50,
      search: debouncedSearch || undefined,
      isActive: true,
    }),
    [after, before, debouncedSearch],
  );

  const emailResult = useNewsletterSubscriptions(
    queryParams,
    { keepPreviousData: true },
    canReadSubscribers && !isTelegram,
  );
  const telegramResult = useTelegramSubscriptions(
    queryParams,
    { keepPreviousData: true },
    canReadSubscribers && isTelegram,
  );

  const activeQuery = isTelegram ? telegramResult : emailResult;
  const hasPrev = Boolean(activeQuery.data?.before);
  const hasNext = Boolean(activeQuery.data?.after);

  const rows = useMemo<DrawerRow[]>(() => {
    if (isTelegram) {
      return (telegramResult.data?.subscribers ?? []).map(
        (sub: TelegramSubscriberProfile) => {
          const address = sub.telegramUserId.toString();
          const name = telegramDisplayName(sub);
          const username = sub.telegramUsername
            ? `@${sub.telegramUsername} · `
            : "";
          const label = `${name}${sub.telegramUsername ? ` · @${sub.telegramUsername}` : ""} · ID ${sub.telegramUserId}`;
          return {
            address,
            key: recipientKey(address, "telegram"),
            primary: name,
            secondary: `${username}ID ${sub.telegramUserId}`,
            subscriberId: sub.id,
            displayName: name,
            label,
          };
        },
      );
    }

    return (emailResult.data?.subscribers ?? []).map((sub: SubscriberProfile) => {
      const dateText = formatDateShort(sub.subscribedAt || sub.createdAt, locale);
      return {
        address: sub.email,
        key: recipientKey(sub.email, "email"),
        primary: sub.email,
        secondary: dateText || undefined,
        subscriberId: sub.id,
        label: sub.email,
      };
    });
  }, [
    emailResult.data?.subscribers,
    isTelegram,
    locale,
    telegramResult.data?.subscribers,
  ]);

  const selectedKeySet = useMemo(
    () => new Set(draftRecipients.map((address) => recipientKey(address, channel))),
    [channel, draftRecipients],
  );

  const toggleRow = (row: DrawerRow) => {
    setLimitWarning(false);
    if (selectedKeySet.has(row.key)) {
      setDraftRecipients((prev) =>
        prev.filter((address) => recipientKey(address, channel) !== row.key),
      );
      return;
    }

    if (draftRecipients.length >= MAX_RECIPIENTS) {
      setLimitWarning(true);
      return;
    }

    setDraftKnown((prev) => ({
      ...prev,
      [row.key]: {
        id: row.subscriberId,
        displayName: row.displayName,
        label: row.label,
      },
    }));
    setDraftRecipients((prev) =>
      normalizeRecipients([...prev, row.address], channel),
    );
  };

  const selectCurrentPage = () => {
    const missing = rows.filter((row) => !selectedKeySet.has(row.key));
    if (missing.length === 0) return;

    const remaining = Math.max(0, MAX_RECIPIENTS - draftRecipients.length);
    if (remaining === 0 || missing.length > remaining) {
      setLimitWarning(true);
    } else {
      setLimitWarning(false);
    }

    const toAdd = missing.slice(0, remaining);
    if (toAdd.length === 0) return;

    setDraftKnown((prev) => {
      const next = { ...prev };
      for (const row of toAdd) {
        next[row.key] = {
          id: row.subscriberId,
          displayName: row.displayName,
          label: row.label,
        };
      }
      return next;
    });
    setDraftRecipients((prev) =>
      normalizeRecipients(
        [...prev, ...toAdd.map((item) => item.address)],
        channel,
      ),
    );
  };

  const deselectCurrentPage = () => {
    setLimitWarning(false);
    const pageKeys = new Set(rows.map((row) => row.key));
    setDraftRecipients((prev) =>
      prev.filter((address) => !pageKeys.has(recipientKey(address, channel))),
    );
  };

  const allOnPageSelected =
    rows.length > 0 && rows.every((row) => selectedKeySet.has(row.key));
  const bulkBlocked = shouldBlockDrawerBulkActions(
    activeQuery.isValidating,
    searchInput,
    debouncedSearch,
  );

  return (
    <div className="flex h-full flex-col justify-between gap-4">
      <div className="flex min-h-0 flex-1 flex-col gap-3">
        <Input
          allowClear
          prefix={<SearchOutlined className="text-[var(--text-secondary)]" />}
          value={searchInput}
          onChange={(event) => handleSearchChange(event.target.value)}
          placeholder={t.drawerSearchPlaceholder}
          className="!h-9 !rounded-lg !border-[var(--border-subtle)] text-xs"
        />

        <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
          <span className="text-[var(--text-secondary)]">
            {t.drawerSubtitle}
          </span>
          <div className="flex items-center gap-2">
            <Button
              type="link"
              size="small"
              disabled={bulkBlocked || rows.length === 0 || allOnPageSelected}
              onClick={selectCurrentPage}
              className="!min-h-[36px] !px-1 text-xs !font-semibold !text-[#235c52] dark:!text-[#34d399]"
            >
              {t.drawerSelectPage}
            </Button>
            <span className="text-[var(--border-subtle)]">|</span>
            <Button
              type="link"
              size="small"
              disabled={
                bulkBlocked || rows.every((row) => !selectedKeySet.has(row.key))
              }
              onClick={deselectCurrentPage}
              className="!min-h-[36px] !px-1 text-xs !text-[var(--text-secondary)] hover:!text-rose-500"
            >
              {t.drawerDeselectPage}
            </Button>
          </div>
        </div>

        {limitWarning && (
          <Alert
            showIcon
            type="warning"
            title={t.drawerLimitWarning}
            className="rounded-lg text-xs"
          />
        )}

        {Boolean(activeQuery.error) && (
          <Alert
            showIcon
            type="error"
            title={t.loadSubscribersError}
            description={getApiErrorMessage(activeQuery.error)}
            className="rounded-lg text-xs"
          />
        )}

        <div className="min-h-0 flex-1 overflow-y-auto rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-muted)]">
          {activeQuery.isLoading ? (
            <div className="grid h-56 place-items-center">
              <Spin />
            </div>
          ) : rows.length === 0 ? (
            <div className="grid h-56 place-items-center p-4">
              <AdminEmptyState title={t.drawerEmpty} />
            </div>
          ) : (
            <div className="divide-y divide-[var(--border-subtle)] bg-[var(--surface-card)]">
              {rows.map((row) => {
                const checked = selectedKeySet.has(row.key);
                return (
                  <label
                    key={row.key}
                    className={`flex cursor-pointer items-center justify-between gap-3 px-3.5 py-2.5 min-h-[44px] transition-colors ${
                      checked
                        ? "bg-[var(--primary-light)]"
                        : "hover:bg-[var(--surface-muted)]"
                    }`}
                  >
                    <div className="flex min-w-0 items-center gap-3">
                      <Checkbox
                        checked={checked}
                        onChange={() => toggleRow(row)}
                      />
                      <div className="min-w-0">
                        <div className="truncate text-sm font-semibold text-foreground">
                          {row.primary}
                        </div>
                        {row.secondary && (
                          <div className="truncate text-xs text-text-secondary tabular-nums">
                            {row.secondary}
                          </div>
                        )}
                      </div>
                    </div>
                    {checked && (
                      <AdminStatusBadge
                        tone="success"
                        label={t.drawerAlreadySelected}
                      />
                    )}
                  </label>
                );
              })}
            </div>
          )}
        </div>

        <div className="overflow-hidden rounded-xl border border-[var(--border-subtle)]">
          <CursorPagination
            hasPrev={hasPrev}
            hasNext={hasNext}
            count={rows.length}
            currentPage={currentPage}
            isLoading={bulkBlocked}
            onPrev={() => {
              if (!activeQuery.data?.before) return;
              setBefore(activeQuery.data.before);
              setAfter(undefined);
              setCurrentPage((page) => Math.max(1, page - 1));
            }}
            onNext={() => {
              if (!activeQuery.data?.after) return;
              setAfter(activeQuery.data.after);
              setBefore(undefined);
              setCurrentPage((page) => page + 1);
            }}
          />
        </div>
      </div>

      {/* Footer */}
      <div className="flex flex-wrap items-center justify-between gap-3 border-t border-(--border-subtle) pt-3">
        <span className="text-xs text-[var(--text-secondary)] tabular-nums">
          {t.drawerSelectedLabel}{" "}
          <strong className="font-mono text-[var(--foreground)]">
            {draftRecipients.length}/{MAX_RECIPIENTS}
          </strong>
        </span>
        <div className="flex items-center gap-2">
          <Button
            onClick={onClose}
            className="!min-h-[44px] sm:!min-h-[36px] sm:!h-9 !rounded-lg !border-[var(--border-subtle)] text-xs"
          >
            {t.drawerCancel}
          </Button>
          <Button
            type="primary"
            onClick={() => {
              onApply(draftRecipients, draftKnown);
              onClose();
            }}
            className="!min-h-[44px] sm:!min-h-[36px] sm:!h-9 !rounded-lg !border-0 !bg-[#235c52] hover:!bg-[#1b4941] dark:!bg-[#2a6f63] dark:hover:!bg-[#358376] text-xs font-semibold text-white tabular-nums"
          >
            {t.drawerApply} ({draftRecipients.length})
          </Button>
        </div>
      </div>
    </div>
  );
}

export function RecipientPickerDrawer({
  open,
  channel,
  selectedRecipients,
  knownRecipients,
  canReadSubscribers,
  onClose,
  onApply,
}: RecipientPickerDrawerProps) {
  const { dict } = useLanguage();
  const t = dict.broadcastCompose;

  return (
    <Drawer
      open={open}
      onClose={onClose}
      title={t.drawerTitle}
      size="min(540px, 100vw)"
      destroyOnHidden
      styles={{ body: { padding: 16 } }}
    >
      {open && (
        <DrawerBody
          key={channel}
          channel={channel}
          selectedRecipients={selectedRecipients}
          knownRecipients={knownRecipients}
          canReadSubscribers={canReadSubscribers}
          onClose={onClose}
          onApply={onApply}
        />
      )}
    </Drawer>
  );
}
