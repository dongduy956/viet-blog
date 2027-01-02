import type { ReactNode } from "react";
import { Form, Switch } from "antd";

export function SettingsSection({ title, description, children }: {
  title: string;
  description: string;
  children: ReactNode;
}) {
  return (
    <section className="grid grid-cols-1 items-start gap-4 border-t border-(--border-subtle) pt-6 first:border-0 first:pt-0 lg:grid-cols-[260px_minmax(0,1fr)] lg:gap-6">
      <div className="space-y-1">
        <h2 className="m-0 text-[15px] font-semibold text-foreground">{title}</h2>
        <p className="m-0 text-[13px] leading-relaxed text-text-secondary">{description}</p>
      </div>
      <div className="min-w-0 rounded-xl border border-(--border-subtle) bg-(--surface-card) p-5 sm:p-6">
        {children}
      </div>
    </section>
  );
}

export function SwitchField({ name, title, description, disabled }: {
  name: string;
  title: string;
  description: ReactNode;
  disabled?: boolean;
}) {
  return (
    <div className="flex items-start justify-between gap-4 border-b border-(--border-subtle) py-4 first:pt-0 last:border-0 last:pb-0">
      <div className="min-w-0">
        <div className="text-sm font-semibold text-foreground">{title}</div>
        <p className="m-0 mt-0.5 text-[13px] leading-relaxed text-text-secondary">{description}</p>
      </div>
      <Form.Item name={name} valuePropName="checked" noStyle>
        <Switch aria-label={title} disabled={disabled} className="mt-0.5! shrink-0" />
      </Form.Item>
    </div>
  );
}
