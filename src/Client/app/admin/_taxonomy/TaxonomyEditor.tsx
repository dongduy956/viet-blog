import { useEffect, useState } from "react";
import { App, Button, Form, Input, InputNumber, Select, Switch, Tooltip } from "antd";
import { LinkOutlined, SyncOutlined } from "@ant-design/icons";
import { AdminFormDrawer } from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import { useMediaFiles } from "@/services/mediaService";
import { slugifyTitle } from "@/services/postFormHelpers";
import { useTaxonomyCatalog, type TaxonomyRow } from "@/services/taxonomyCatalog";
import { useMediaUrls } from "@/hooks/usePublicPostViews";
import { normalizeApiData } from "@/libs/api/normalize";
import type { TaxonomyKind } from "../_layout/taxonomy";
import { TaxonomyIcon } from "./TaxonomyIcon";
import styles from "./taxonomy.module.css";

export type TaxonomyFields = Pick<TaxonomyRow,
  "name" | "slug" | "description" | "isActive" | "parentId" | "sortOrder" | "coverMediaId"
>;

interface SelectorProps {
  value?: number;
  onChange?: (id?: number) => void;
}

function useLookup() {
  const [input, setInput] = useState("");
  const [search, setSearch] = useState("");
  useEffect(() => {
    const timer = setTimeout(() => setSearch(input.trim()), 300);
    return () => clearTimeout(timer);
  }, [input]);
  return { search, showSearch: { filterOption: false as const, onSearch: setInput } };
}

function ParentSelect({ value, onChange, item }: SelectorProps & { item?: TaxonomyRow }) {
  const { locale, dict } = useLanguage();
  const vi = locale === "vi";
  const { search, showSearch } = useLookup();
  const { items, loading, error, refresh } = useTaxonomyCatalog("categories", { search });
  const options = items.filter((row) => row.id !== item?.id)
    .map((row) => ({ value: row.id, label: row.name }));
  if (!search && item?.parentId && !options.some((opt) => opt.value === item.parentId)) {
    options.unshift({ value: item.parentId, label: item.parentName || `#${item.parentId}` });
  }
  return (
    <Select
      aria-label={vi ? "Chuyên mục cha" : "Parent category"}
      placeholder={vi ? "Không có cấp cha" : "No parent"}
      allowClear
      value={value}
      onChange={onChange}
      options={options}
      showSearch={showSearch}
      loading={loading}
      notFoundContent={error ? <Button onClick={() => void refresh()}>{dict.common.retry}</Button> : dict.admin.noResults}
    />
  );
}

function CoverSelect({ value, onChange }: SelectorProps) {
  const { locale, dict } = useLanguage();
  const vi = locale === "vi";
  const { search, showSearch } = useLookup();
  const { data, isLoading, error, mutate } = useMediaFiles({ limit: 100, search });
  const files = normalizeApiData(data?.files ?? []).filter((file) => file.mimeType?.startsWith("image/"));
  const options = files.map((file) => ({ value: file.id, label: file.originalFileName || file.fileName }));
  const { data: urls } = useMediaUrls(value ? [value] : []);
  return (
    <div className={styles.coverPicker}>
      <TaxonomyIcon kind="series" url={value ? urls?.[value] : undefined} />
      <Select
        aria-label={vi ? "Ảnh bìa" : "Cover image"}
        className="min-w-0 flex-1"
        placeholder={vi ? "Tìm ảnh trong thư viện" : "Find an image in the library"}
        allowClear
        value={value}
        onChange={onChange}
        labelRender={({ label, value: id }) => label || `#${id}`}
        showSearch={showSearch}
        options={options}
        loading={isLoading}
        notFoundContent={error ? <Button onClick={() => void mutate()}>{dict.common.retry}</Button> : dict.admin.noResults}
      />
    </div>
  );
}

interface Props {
  kind: TaxonomyKind;
  item?: TaxonomyRow;
  canBrowseMedia: boolean;
  title: string;
  saving: boolean;
  onClose: () => void;
  onSave: (fields: TaxonomyFields) => void;
}

export function TaxonomyEditor({ kind, item, canBrowseMedia, title, saving, onClose, onSave }: Props) {
  const { locale, dict } = useLanguage();
  const vi = locale === "vi";
  const labels = dict.adminTaxonomy;
  const { modal } = App.useApp();
  const [form] = Form.useForm<TaxonomyFields>();
  const [autoSlug, setAutoSlug] = useState(!item);
  const category = kind === "categories";
  const tag = kind === "tags";
  const name = category ? labels.categoryName : tag ? labels.tagName : labels.seriesName;
  const placeholder = category ? labels.categoryNamePlaceholder : tag ? labels.tagNamePlaceholder : labels.seriesNamePlaceholder;
  const slug = category ? labels.categorySlug : tag ? labels.tagSlug : labels.seriesSlug;
  const generate = vi ? "Tạo lại từ tên" : "Generate from name";
  const active = vi ? "Đang hoạt động" : "Active";

  function close() {
    if (!form.isFieldsTouched()) return onClose();
    modal.confirm({
      centered: true,
      title: vi ? "Bỏ các thay đổi chưa lưu?" : "Discard unsaved changes?",
      okText: vi ? "Bỏ thay đổi" : "Discard",
      cancelText: vi ? "Tiếp tục sửa" : "Keep editing",
      okButtonProps: { danger: true },
      focusable: { autoFocusButton: "cancel" },
      onOk: onClose,
    });
  }

  return (
    <AdminFormDrawer
      open
      width={520}
      title={title}
      subtitle={item ? `#${item.id} · ${item.name}` : dict.adminTaxonomy[`${kind}Subtitle`]}
      onClose={close}
      onSubmit={() => form.submit()}
      okText={item ? dict.common.save : dict.common.create}
      cancelText={dict.common.cancel}
      loading={saving}
    >
      <Form<TaxonomyFields>
        form={form}
        layout="vertical"
        disabled={saving}
        className={styles.editor}
        scrollToFirstError={{ focus: true }}
        initialValues={{
          name: item?.name,
          slug: item?.slug,
          description: item?.description,
          sortOrder: item?.sortOrder ?? 0,
          parentId: item?.parentId || undefined,
          coverMediaId: item?.coverMediaId || undefined,
          isActive: item ? !!item.isActive : true,
        }}
        onValuesChange={(changed: Partial<TaxonomyFields>) => {
          if ("slug" in changed) setAutoSlug(false);
          if (autoSlug && "name" in changed) form.setFieldValue("slug", slugifyTitle(changed.name ?? ""));
        }}
        onFinish={(values) => onSave({
          ...values,
          name: values.name.trim(),
          slug: values.slug.trim(),
          description: values.description?.trim() ?? "",
          coverMediaId: canBrowseMedia ? values.coverMediaId : item?.coverMediaId,
        })}
      >
        <Form.Item name="name" label={name} rules={[{ required: true, whitespace: true, message: labels.nameRequired }]}>
          <Input autoFocus prefix={tag ? "#" : undefined} placeholder={placeholder} />
        </Form.Item>
        <Form.Item
          name="slug"
          label={slug}
          rules={[{ required: true, whitespace: true, message: labels.slugRequired }]}
          extra={vi ? "Dùng chữ thường không dấu, số và dấu gạch ngang." : "Use lowercase letters, numbers and hyphens."}
        >
          <Input
            prefix={<LinkOutlined />}
            placeholder={category ? "suc-khoe" : tag ? "thien-dinh" : "song-toi-gian"}
            suffix={
              <Tooltip title={generate}>
                <Button
                  type="text"
                  aria-label={generate}
                  icon={<SyncOutlined />}
                  onClick={() => {
                    setAutoSlug(true);
                    form.setFieldValue("slug", slugifyTitle(form.getFieldValue("name") || ""));
                  }}
                />
              </Tooltip>
            }
          />
        </Form.Item>
        <Form.Item name="description" label={vi ? "Mô tả" : "Description"}>
          <Input.TextArea autoSize={{ minRows: 3, maxRows: 8 }} placeholder={vi ? "Viết mô tả ngắn…" : "Add a short description…"} />
        </Form.Item>
        {category && (
          <div className={styles.hierarchy}>
            <Form.Item name="parentId" label={vi ? "Chuyên mục cha" : "Parent category"}>
              <ParentSelect item={item} />
            </Form.Item>
            <Form.Item name="sortOrder" label={vi ? "Thứ tự hiển thị" : "Sort order"}>
              <InputNumber precision={0} className="w-full!" />
            </Form.Item>
          </div>
        )}
        {kind === "series" && canBrowseMedia && (
          <Form.Item name="coverMediaId" label={vi ? "Ảnh bìa" : "Cover image"}>
            <CoverSelect />
          </Form.Item>
        )}
        {item && (
          <div className={styles.visibility}>
            <div>
              <strong>{active}</strong>
              <p>{vi ? "Tắt để ẩn mục này trên trang công khai." : "Turn off to hide this item from the public site."}</p>
            </div>
            <Form.Item name="isActive" valuePropName="checked" noStyle>
              <Switch aria-label={active} />
            </Form.Item>
          </div>
        )}
      </Form>
    </AdminFormDrawer>
  );
}
