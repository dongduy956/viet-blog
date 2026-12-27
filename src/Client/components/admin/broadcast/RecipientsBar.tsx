"use client";

import { TeamOutlined, UserAddOutlined } from "@ant-design/icons";
import { Alert, Button, Form, Select } from "antd";
import { useLanguage } from "@/contexts/LanguageContext";
import { getApiErrorMessage } from "@/libs/api";
import type { BroadcastChannel } from "@/services/broadcastService";
import {
  EMAIL_PATTERN,
  MAX_RECIPIENTS,
  TELEGRAM_USER_ID_PATTERN,
  normalizeRecipients,
} from "./emailTemplates";

interface RecipientsBarProps {
  channel: BroadcastChannel;
  recipientCount: number;
  canReadSubscribers: boolean;
  subscribersLoading: boolean;
  subscriberError?: unknown;
  subscriberOptions: Array<{ value: string; label: string }>;
  disabled?: boolean;
  onSearchSubscribers: (query: string) => void;
  onSelectSubscriber: (address: string) => void;
  onClearAll: () => void;
  onOpenDrawer: () => void;
}

export function RecipientsBar({
  channel,
  recipientCount,
  canReadSubscribers,
  subscribersLoading,
  subscriberError,
  subscriberOptions,
  disabled = false,
  onSearchSubscribers,
  onSelectSubscriber,
  onClearAll,
  onOpenDrawer,
}: RecipientsBarProps) {
  const { dict, locale } = useLanguage();
  const heading = locale === "en" ? "Recipients" : "Người nhận";
  const t = dict.broadcastCompose;
  const isTelegram = channel === "telegram";

  return (
    <section className="rounded-2xl border border-(--border-subtle) bg-(--surface-card) p-4">
      <div className="flex flex-col gap-3 lg:flex-row lg:items-start">
        <div className="flex shrink-0 items-center gap-2 lg:pt-1.5">
          <h2 className="m-0 text-base font-semibold text-foreground">{heading}</h2>
          <span
            className="rounded-full bg-(--primary-light) px-2.5 py-1 text-xs font-semibold tabular-nums text-primary-ink"
            data-testid="recipient-count-pill"
          >
            {recipientCount}/{MAX_RECIPIENTS}
          </span>
        </div>

        {/* Inline Tag Select */}
        <div className="min-w-0 flex-1">
          <Form.Item
            name="recipients"
            className="!mb-0"
            rules={[
              {
                validator: (_, values: string[] | undefined) => {
                  const recipients = normalizeRecipients(values ?? [], channel);
                  if (recipients.length === 0) {
                    return Promise.reject(new Error(t.recipientsRequiredError));
                  }
                  if (recipients.length > MAX_RECIPIENTS) {
                    return Promise.reject(new Error(t.recipientsMaxError));
                  }
                  const invalid = recipients.find((address) =>
                    isTelegram
                      ? !TELEGRAM_USER_ID_PATTERN.test(address) ||
                        address === "0"
                      : !EMAIL_PATTERN.test(address),
                  );
                  if (invalid) {
                    return Promise.reject(
                      new Error(
                        `${
                          isTelegram
                            ? t.recipientsInvalidTelegram
                            : t.recipientsInvalidEmail
                        }: ${invalid}`,
                      ),
                    );
                  }
                  return Promise.resolve();
                },
              },
            ]}
          >
            <Select
              aria-label={heading}
              mode="tags"
              allowClear
              showSearch
              disabled={disabled}
              loading={subscribersLoading}
              filterOption={false}
              options={subscriberOptions}
              tokenSeparators={[",", ";", "\n"]}
              maxTagCount="responsive"
              placeholder={
                <>
                  <span className="max-sm:hidden">
                    {isTelegram ? t.recipientsPlaceholderTelegram : t.recipientsPlaceholderEmail}
                  </span>
                  <span className="sm:hidden">
                    {isTelegram ? t.recipientsEnterTelegram : t.recipientsEnterEmail}
                  </span>
                </>
              }
              onSearch={onSearchSubscribers}
              onSelect={onSelectSubscriber}
              onBlur={() => onSearchSubscribers("")}
              className="w-full text-xs"
              notFoundContent={
                subscribersLoading
                  ? t.recipientsLoading
                  : canReadSubscribers
                    ? t.recipientsEmpty
                    : isTelegram
                      ? t.recipientsEnterTelegram
                      : t.recipientsEnterEmail
              }
            />
          </Form.Item>
        </div>

        {/* Action Buttons */}
        <div className="flex shrink-0 flex-wrap items-center gap-2 max-lg:justify-end">
          {recipientCount > 0 && (
            <Button
              type="text"
              size="small"
              danger
              disabled={disabled}
              onClick={onClearAll}
              className="!min-h-[36px] sm:!h-9 !rounded-lg !px-2.5 !text-xs !font-medium"
            >
              {t.clearAll}
            </Button>
          )}
          <Button
            icon={canReadSubscribers ? <UserAddOutlined /> : <TeamOutlined />}
            disabled={disabled || !canReadSubscribers}
            onClick={onOpenDrawer}
            title={!canReadSubscribers ? t.noReadSubscribersTitle : undefined}
            className="!rounded-lg !font-medium !text-primary-ink max-sm:grow"
          >
            {t.pickFromList}
          </Button>
        </div>
      </div>

      {!canReadSubscribers && (
        <Alert
          className="mt-2.5 rounded-lg"
          showIcon
          type="info"
          title={t.noReadSubscribersTitle}
          description={t.noReadSubscribersDesc}
        />
      )}

      {Boolean(subscriberError) && (
        <Alert
          className="mt-2.5 rounded-lg"
          showIcon
          type="warning"
          title={t.loadSubscribersError}
          description={getApiErrorMessage(subscriberError)}
        />
      )}
    </section>
  );
}
