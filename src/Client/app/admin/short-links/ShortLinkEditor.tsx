import { useEffect, useState } from "react";
import { Alert, App, Button, Collapse, DatePicker, Form, Input, Radio, Select, Switch, Tooltip } from "antd";
import { LinkOutlined, SyncOutlined } from "@ant-design/icons";
import dayjs, { type Dayjs } from "dayjs";
import { AdminFormDrawer } from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import { getApiErrorMessage } from "@/libs/api";
import { usePosts } from "@/services/postService";
import {
  createShortLink, SHORT_LINK_CODE, SHORT_LINK_PASSWORD, shortLinkChanges, shortLinkProblem, suggestPassword,
  updateShortLink, type ShortLink, type ShortLinkFields,
} from "@/services/shortLinkService";
import { usePublicAuthors } from "@/services/userService";
import styles from "./shortLinks.module.css";

type Values = Omit<ShortLinkFields, "targetId" | "expiresAt"> & {
  postId?: number;
  authorId?: number;
  expiresAt?: Dayjs | null;
};

interface TargetSelectProps {
  id?: string;
  value?: number;
  onChange?: (id?: number) => void;
  kind: "post" | "author";
  /** What the link points at now, which the search may not return. */
  current?: { value: number; label: string };
}

function TargetSelect({ id, value, onChange, kind, current }: TargetSelectProps) {
  const { dict } = useLanguage();
  const [input, setInput] = useState("");
  const [search, setSearch] = useState("");
  useEffect(() => {
    const timer = setTimeout(() => setSearch(input.trim()), 300);
    return () => clearTimeout(timer);
  }, [input]);

  const params = { search: search || undefined, limit: 20 };
  const posts = usePosts(params, undefined, kind === "post");
  const authors = usePublicAuthors(params, undefined, kind === "author");
  const { isLoading, error, mutate } = kind === "post" ? posts : authors;
  const options = kind === "post"
    ? (posts.data?.posts ?? []).map((post) => ({ value: Number(post.id), label: post.title }))
    : (authors.data?.users ?? []).map((user) => ({ value: Number(user.id), label: user.displayName || user.username }));
  if (!search && current && !options.some((option) => option.value === current.value)) options.unshift(current);

  return (
    <Select
      id={id}
      value={value}
      onChange={onChange}
      options={options}
      showSearch={{ filterOption: false, onSearch: setInput }}
      loading={isLoading}
      placeholder={kind === "post" ? dict.adminShortLinks.choosePost : dict.adminShortLinks.chooseAuthor}
      notFoundContent={error ? <Button onClick={() => void mutate()}>{dict.common.retry}</Button> : dict.admin.noResults}
    />
  );
}

interface Props {
  link?: ShortLink;
  onClose: () => void;
  onSaved: (link: ShortLink) => void;
}

export function ShortLinkEditor({ link, onClose, onSaved }: Props) {
  const { message, modal } = App.useApp();
  const { dict } = useLanguage();
  const t = dict.adminShortLinks;
  const [form] = Form.useForm<Values>();
  const [saving, setSaving] = useState(false);
  const targetType = Form.useWatch("targetType", form) ?? link?.targetType ?? "post";
  const passwordMode = Form.useWatch("passwordMode", form);
  const current = (kind: ShortLink["targetType"]) =>
    link?.targetType === kind ? { value: link.targetId, label: link.targetLabel || `#${link.targetId}` } : undefined;

  function close() {
    if (!form.isFieldsTouched()) return onClose();
    modal.confirm({
      centered: true,
      title: t.discardTitle,
      okText: t.discard,
      cancelText: t.keepEditing,
      okButtonProps: { danger: true },
      focusable: { autoFocusButton: "cancel" },
      onOk: onClose,
    });
  }

  async function save({ postId, authorId, expiresAt, ...values }: Values) {
    const fields: ShortLinkFields = {
      ...values,
      targetId: values.targetType === "post" ? postId : authorId,
      expiresAt: expiresAt?.toISOString(),
    };
    setSaving(true);
    try {
      if (link) {
        const changes = shortLinkChanges(link, fields);
        onSaved(Object.keys(changes).length ? await updateShortLink(link.id, changes) : link);
      } else onSaved(await createShortLink(fields));
    } catch (error) {
      const problem = shortLinkProblem(error);
      if (!problem) return void message.error(getApiErrorMessage(error, dict.common.errorOccurred));
      const post = values.targetType === "post";
      const [name, text] = {
        code: ["code", t.codeTaken],
        targetUrl: ["targetUrl", t.urlRequired],
        targetId: post ? ["postId", t.postRequired] : ["authorId", t.authorRequired],
        expiresAt: ["expiresAt", t.expiresPast],
      }[problem] as [keyof Values, string];
      form.setFields([{ name, errors: [text] }]);
      form.scrollToField(name, { focus: true });
    } finally {
      setSaving(false);
    }
  }

  const state = (
    <div className={styles.toggle}>
      <div>
        <strong>{t.isActive}</strong>
        <p>{t.isActiveHint}</p>
      </div>
      <Form.Item name="isActive" valuePropName="checked" noStyle>
        <Switch aria-label={t.isActive} />
      </Form.Item>
    </div>
  );
  const note = (
    <Form.Item name="note" label={t.note}>
      <Input maxLength={500} placeholder={t.notePlaceholder} />
    </Form.Item>
  );

  return (
    <AdminFormDrawer
      open
      width={540}
      title={link ? t.edit : t.create}
      subtitle={link ? `/s/${link.code}` : undefined}
      onClose={close}
      onSubmit={() => form.submit()}
      okText={link ? dict.common.save : t.create}
      cancelText={dict.common.cancel}
      loading={saving}
    >
      <Form<Values>
        form={form}
        layout="vertical"
        disabled={saving}
        className={styles.editor}
        scrollToFirstError={{ focus: true }}
        initialValues={{
          targetType: link?.targetType ?? "post",
          postId: current("post")?.value,
          authorId: current("author")?.value,
          targetUrl: link?.targetType === "url" ? link.targetUrl : undefined,
          note: link?.note,
          utmSource: link?.utmSource,
          utmMedium: link?.utmMedium,
          utmCampaign: link?.utmCampaign,
          passwordMode: "keep",
          expiresAt: link?.expiresAt ? dayjs(link.expiresAt) : undefined,
          isActive: link?.isActive ?? true,
        }}
        onFinish={(values) => void save({ ...values, targetType })}
      >
        {link?.isShared ? (
          <>
            <Alert showIcon type="info" className="mb-5!" title={t.sharedNotice} />
            {note}
            {state}
          </>
        ) : (
          <>
            <Form.Item name="targetType" label={t.targetType}>
              <Radio.Group block optionType="button" options={[
                { value: "post", label: t.post }, { value: "author", label: t.author }, { value: "url", label: t.url },
              ]} />
            </Form.Item>
            {targetType === "post" && (
              <Form.Item key="post" name="postId" label={t.post} rules={[{ required: true, message: t.postRequired }]}>
                <TargetSelect kind="post" current={current("post")} />
              </Form.Item>
            )}
            {targetType === "author" && (
              <Form.Item key="author" name="authorId" label={t.author} rules={[{ required: true, message: t.authorRequired }]}>
                <TargetSelect kind="author" current={current("author")} />
              </Form.Item>
            )}
            {targetType === "url" && (
              <Form.Item key="url" name="targetUrl" label={t.url} rules={[{ required: true, whitespace: true, message: t.urlRequired }]}>
                <Input inputMode="url" maxLength={2048} autoComplete="off" placeholder="https://" />
              </Form.Item>
            )}
            {!link && (
              <Form.Item name="code" label={t.code} extra={t.codeHint}
                normalize={(value: string) => value.trimStart().replace(/\s+/g, "-").toLowerCase()}
                rules={[{ pattern: SHORT_LINK_CODE, message: t.codeHint }]}>
                <Input prefix={<span className="text-text-secondary"><LinkOutlined /> /s/</span>} maxLength={50}
                  autoComplete="off" autoCapitalize="none" spellCheck={false} placeholder={t.codePlaceholder} />
              </Form.Item>
            )}
            {note}
            <Form.Item name="passwordMode" label={t.password}>
              <Radio.Group block optionType="button" options={link?.hasPassword
                ? [{ value: "keep", label: t.passwordKeep }, { value: "set", label: t.passwordChange }, { value: "remove", label: t.passwordRemove }]
                : [{ value: "keep", label: t.passwordNone }, { value: "set", label: t.passwordSet }]} />
            </Form.Item>
            {passwordMode === "set" && (
              <Form.Item name="password" extra={t.passwordHint}
                rules={[{ required: true, ...SHORT_LINK_PASSWORD, message: t.passwordLength }]}>
                <Input aria-label={t.password} maxLength={SHORT_LINK_PASSWORD.max} autoComplete="off" autoCapitalize="none"
                  spellCheck={false}
                  suffix={
                    <Tooltip title={t.suggest}>
                      <Button type="text" aria-label={t.suggest} icon={<SyncOutlined />}
                        onClick={() => {
                          form.setFieldValue("password", suggestPassword());
                          void form.validateFields(["password"]);
                        }} />
                    </Tooltip>
                  } />
              </Form.Item>
            )}
            <Form.Item name="expiresAt" label={t.expiresAt} rules={[{
              validator: async (_, value?: Dayjs | null) => {
                const changed = value && value.valueOf() !== Date.parse(link?.expiresAt ?? "");
                if (changed && value.valueOf() <= Date.now()) throw new Error(t.expiresPast);
              },
            }]}>
              <DatePicker className="w-full" showTime={{ format: "HH:mm" }} format="DD/MM/YYYY HH:mm" needConfirm={false}
                placeholder={t.expiresPlaceholder}
                disabledDate={(day) => day.endOf("day").valueOf() < Date.now()} />
            </Form.Item>
            <Collapse ghost className={styles.utm}
              defaultActiveKey={link?.utmSource || link?.utmMedium || link?.utmCampaign ? "utm" : undefined}
              items={[{
                key: "utm",
                label: t.utm,
                forceRender: true,
                children: (
                  <>
                    <p>{t.utmHint}</p>
                    <div className={styles.labels}>
                      <Form.Item name="utmSource" label={t.utmSource}><Input maxLength={100} placeholder="facebook" /></Form.Item>
                      <Form.Item name="utmMedium" label={t.utmMedium}><Input maxLength={100} placeholder="social" /></Form.Item>
                      <Form.Item name="utmCampaign" label={t.utmCampaign}><Input maxLength={100} placeholder="hoi-sach" /></Form.Item>
                    </div>
                  </>
                ),
              }]} />
            {state}
          </>
        )}
      </Form>
    </AdminFormDrawer>
  );
}
