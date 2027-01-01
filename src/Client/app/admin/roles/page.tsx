"use client";

import { useEffect, useMemo, useState } from "react";
import dayjs from "dayjs";
import {
  App,
  Button,
  DatePicker,
  Form,
  Input,
  InputNumber,
  Popconfirm,
  Select,
  Space,
  Switch,
  Tooltip,
  type TableColumnsType,
} from "antd";
import {
  DeleteOutlined,
  EditOutlined,
  PlusOutlined,
  ReloadOutlined,
  SafetyCertificateOutlined,
} from "@ant-design/icons";
import { ImportButton } from "@/components/admin/ImportButton";
import { RoleExportButton } from "@/components/admin/RoleExportButton";
import {
  AdminBulkBar,
  AdminDataSurface,
  AdminEmptyState,
  AdminFilterBar,
  AdminFormDrawer,
  AdminPageHeader,
  AdminStatusBadge,
  type AdminFilterChip,
} from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import {
  getApiErrorMessage,
  type CreateRoleRequest,
  type RoleProfileMessage,
  type UpdateRoleRequest,
} from "@/libs/api";
import {
  useCreateRole,
  useDeleteManyRoles,
  useDeleteRole,
  useRoles,
  useUpdateRole,
} from "@/services/roleService";
import { isAdminRole } from "../permissions/adminRole";
import { ACTION_BITS, hasPermission } from "../_layout/permissions";
import { SecurityNav } from "../_layout/SecurityNav";
import { useCurrentAdminAccess } from "../_layout/useAdminAccess";

export default function RolesPage() {
  const { message } = App.useApp();
  const { locale, dict } = useLanguage();
  const isVi = locale === "vi";
  const access = useCurrentAdminAccess();

  const canCreate = hasPermission(access, "roles", ACTION_BITS.create);
  const canUpdate = hasPermission(access, "roles", ACTION_BITS.update);
  const canDelete = hasPermission(access, "roles", ACTION_BITS.delete);

  const [before, setBefore] = useState<string | undefined>();
  const [after, setAfter] = useState<string | undefined>();
  const [pageHistory, setPageHistory] = useState<string[]>([]);
  const [search, setSearch] = useState("");
  const [debouncedSearch, setDebouncedSearch] = useState("");
  const [isSystem, setIsSystem] = useState<boolean | undefined>(undefined);
  const [isActive, setIsActive] = useState<boolean | undefined>(undefined);
  const [dateRange, setDateRange] = useState<
    [dayjs.Dayjs | null, dayjs.Dayjs | null] | null
  >(null);
  const [showAdvanced, setShowAdvanced] = useState(false);
  const [selectedRowKeys, setSelectedRowKeys] = useState<number[]>([]);

  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedSearch(search.trim());
    }, 300);
    return () => clearTimeout(timer);
  }, [search]);

  // Restart paging during render so a new filter is never requested with the old cursor.
  const filterValues = [debouncedSearch, isSystem, isActive, dateRange];
  const [pagedFilterValues, setPagedFilterValues] = useState(filterValues);
  if (filterValues.some((value, index) => value !== pagedFilterValues[index])) {
    setPagedFilterValues(filterValues);
    setBefore(undefined);
    setAfter(undefined);
    setPageHistory([]);
    setSelectedRowKeys([]);
  }

  const createdAtFrom = dateRange?.[0]
    ? dateRange[0].startOf("day").toISOString()
    : undefined;
  const createdAtTo = dateRange?.[1]
    ? dateRange[1].endOf("day").toISOString()
    : undefined;

  const { data, isLoading, mutate, error } = useRoles({
    search: debouncedSearch || undefined,
    isSystem,
    isActive,
    createdAtFrom,
    createdAtTo,
    before,
    after,
  });

  const roles = useMemo(() => data?.roles ?? [], [data?.roles]);
  const afterCursor = data?.after ?? undefined;

  const [drawerOpen, setDrawerOpen] = useState(false);
  const [editingRole, setEditingRole] = useState<RoleProfileMessage | null>(
    null,
  );
  const [form] = Form.useForm<CreateRoleRequest | UpdateRoleRequest>();

  const { trigger: createTrigger, isMutating: creating } = useCreateRole();
  const { trigger: updateTrigger, isMutating: updating } = useUpdateRole();
  const { trigger: deleteTrigger, isMutating: deleting } = useDeleteRole();
  const { trigger: deleteManyTrigger, isMutating: deletingMany } =
    useDeleteManyRoles();

  const resetFilters = () => {
    setSearch("");
    setDebouncedSearch("");
    setIsSystem(undefined);
    setIsActive(undefined);
    setDateRange(null);
  };

  const activeFilterChips = useMemo<AdminFilterChip[]>(() => {
    const chips: AdminFilterChip[] = [];

    if (debouncedSearch) {
      chips.push({
        key: "search",
        label: `${dict.common.search}: ${debouncedSearch}`,
        onRemove: () => {
          setSearch("");
          setDebouncedSearch("");
        },
      });
    }

    if (isSystem !== undefined) {
      chips.push({
        key: "isSystem",
        label: `${dict.adminRoles.colScope}: ${
          isSystem
            ? isVi
              ? "Hệ thống"
              : "System"
            : dict.adminRoles.standardBadge
        }`,
        onRemove: () => setIsSystem(undefined),
      });
    }

    if (isActive !== undefined) {
      chips.push({
        key: "isActive",
        label: `${dict.common.status}: ${
          isActive
            ? dict.adminUsers.statusActive
            : dict.adminUsers.statusInactive
        }`,
        onRemove: () => setIsActive(undefined),
      });
    }

    if (dateRange?.[0] && dateRange?.[1]) {
      chips.push({
        key: "dateRange",
        label: `${dict.adminUsers.colCreatedAt}: ${dateRange[0].format("DD/MM/YYYY")} - ${dateRange[1].format("DD/MM/YYYY")}`,
        onRemove: () => setDateRange(null),
      });
    }

    return chips;
  }, [dateRange, debouncedSearch, dict, isActive, isSystem, isVi]);

  const handleNext = () => {
    if (!afterCursor) return;
    setPageHistory((prev) => [...prev, afterCursor]);
    setBefore(undefined);
    setAfter(afterCursor);
    setSelectedRowKeys([]);
  };

  const handlePrev = () => {
    const prev = pageHistory.slice(0, -1);
    const cursor = prev[prev.length - 1];
    setPageHistory(prev);
    setBefore(cursor);
    setAfter(undefined);
    setSelectedRowKeys([]);
  };

  useEffect(() => {
    if (!drawerOpen) return;
    if (editingRole) {
      form.setFieldsValue({
        id: editingRole.id,
        code: editingRole.code,
        name: editingRole.name,
        description: editingRole.description ?? "",
        isActive: editingRole.isActive ?? false,
      });
    } else {
      form.resetFields();
      form.setFieldsValue({ isActive: true });
    }
  }, [drawerOpen, editingRole, form]);

  const openCreateDrawer = () => {
    if (!canCreate) return;
    setEditingRole(null);
    form.resetFields();
    form.setFieldsValue({ isActive: true });
    setDrawerOpen(true);
  };

  const openEditDrawer = (role: RoleProfileMessage) => {
    if (!canUpdate) return;
    setEditingRole(role);
    form.setFieldsValue({
      id: role.id,
      code: role.code,
      name: role.name,
      description: role.description ?? "",
      isActive: role.isActive ?? false,
    });
    setDrawerOpen(true);
  };

  const closeDrawer = () => {
    setDrawerOpen(false);
    form.resetFields();
    setEditingRole(null);
  };

  const handleDrawerSubmit = async () => {
    if (editingRole ? !canUpdate : !canCreate) return;
    try {
      const values = await form.validateFields();
      if (editingRole) {
        const valueParse = values as UpdateRoleRequest;
        valueParse.id = Number.parseInt(valueParse.id.toString(), 10);
        await updateTrigger(valueParse);
        message.success(dict.adminRoles.updateSuccess);
      } else {
        await createTrigger(values as CreateRoleRequest);
        message.success(dict.adminRoles.createSuccess);
      }
      closeDrawer();
      void mutate();
    } catch (err: unknown) {
      if (err && typeof err === "object" && "errorFields" in err) return;
      message.error(getApiErrorMessage(err, dict.common.errorOccurred));
    }
  };

  const handleDelete = async (id: number) => {
    if (!canDelete) return;
    try {
      await deleteTrigger(id);
      message.success(dict.adminRoles.deleteSuccess);
      setSelectedRowKeys((prev) => prev.filter((k) => k !== id));
      void mutate();
    } catch (err) {
      message.error(getApiErrorMessage(err, dict.common.errorOccurred));
    }
  };

  const handleBatchDelete = async () => {
    if (!canDelete || selectedRowKeys.length === 0) return;
    try {
      const result = await deleteManyTrigger(
        selectedRowKeys.map((x) => Number.parseInt(x.toString(), 10)),
      );
      message.success(
        isVi
          ? `Đã xóa ${result.deletedCount} vai trò.`
          : `Deleted ${result.deletedCount} role(s).`,
      );
      setSelectedRowKeys([]);
      void mutate();
    } catch (err) {
      message.error(getApiErrorMessage(err, dict.common.errorOccurred));
    }
  };

  const itemUnit = isVi ? "vai trò" : "roles";
  const hasActiveFilters = activeFilterChips.length > 0;

  const columns: TableColumnsType<RoleProfileMessage> = [
    {
      title: "ID",
      dataIndex: "id",
      key: "id",
      width: 72,
      render: (id: number) => (
        <span className="font-mono text-xs text-[var(--text-secondary)] tabular-nums">
          #{id}
        </span>
      ),
    },
    {
      title: dict.adminRoles.colRole,
      key: "role",
      render: (_value, record) => (
        <div className="flex items-center gap-2 min-w-0">
          <SafetyCertificateOutlined className="text-xs text-[#235c52] dark:text-[#34d399] shrink-0" />
          <span className="font-semibold text-[var(--foreground)] text-[13px] truncate">
            {record.name}
          </span>
          <span className="inline-flex items-center rounded-md border border-[var(--border-subtle)] bg-[var(--surface-muted)] px-1.5 py-0.5 font-mono text-[11px] font-medium text-[var(--text-secondary)] shrink-0">
            {record.code}
          </span>
        </div>
      ),
    },
    {
      title: dict.adminRoles.descriptionLabel,
      dataIndex: "description",
      key: "description",
      ellipsis: true,
      render: (desc: string) =>
        desc ? (
          <span className="text-xs text-[var(--text-secondary)]">{desc}</span>
        ) : (
          <span className="text-xs text-[var(--text-secondary)]">—</span>
        ),
    },
    {
      title: dict.adminRoles.colScope,
      key: "scope",
      width: 145,
      render: (_value, record) => {
        if (isAdminRole(record)) {
          return (
            <AdminStatusBadge
              tone="info"
              label={dict.adminRoles.grantAllBadge}
            />
          );
        }
        return (
          <AdminStatusBadge
            tone={record.isSystem ? "neutral" : "success"}
            label={
              record.isSystem
                ? isVi
                  ? "Hệ thống"
                  : "System"
                : dict.adminRoles.standardBadge
            }
          />
        );
      },
    },
    {
      title: dict.common.status,
      dataIndex: "isActive",
      key: "isActive",
      width: 130,
      render: (val: boolean) => (
        <AdminStatusBadge
          tone={val ? "success" : "danger"}
          label={
            val ? dict.adminUsers.statusActive : dict.adminUsers.statusInactive
          }
        />
      ),
    },
    {
      title: dict.adminUsers.colCreatedAt,
      dataIndex: "createdAt",
      key: "createdAt",
      width: 130,
      render: (date: string) => (
        <span className="text-xs text-[var(--text-secondary)] font-mono tabular-nums">
          {date
            ? new Date(date).toLocaleDateString(isVi ? "vi-VN" : "en-US")
            : "—"}
        </span>
      ),
    },
    {
      title: dict.common.actions,
      key: "actions",
      width: 110,
      align: "right",
      render: (_value, record) => (
        <Space size={4}>
          {canUpdate && (
            <Tooltip title={dict.common.edit}>
              <Button
                type="text"
                size="small"
                icon={<EditOutlined className="text-xs" />}
                disabled={record.isSystem}
                onClick={() => openEditDrawer(record)}
                aria-label={dict.common.edit}
                className="!min-w-[36px] !min-h-[36px] !w-9 !h-9 rounded-lg text-[var(--text-secondary)] hover:!text-[#235c52] dark:hover:!text-[#34d399] hover:!bg-[var(--primary-light)] disabled:opacity-30"
              />
            </Tooltip>
          )}
          {canDelete && (
            <Popconfirm
              title={dict.adminRoles.deleteConfirmTitle}
              description={dict.adminRoles.deleteConfirmDesc}
              onConfirm={() => void handleDelete(record.id)}
              okText={dict.common.delete}
              cancelText={dict.common.cancel}
              okButtonProps={{ danger: true }}
              disabled={record.isSystem}
            >
              <Tooltip title={dict.common.delete}>
                <Button
                  type="text"
                  size="small"
                  danger
                  icon={<DeleteOutlined className="text-xs" />}
                  disabled={record.isSystem}
                  aria-label={dict.common.delete}
                  className="!min-w-[36px] !min-h-[36px] !w-9 !h-9 rounded-lg hover:!bg-rose-50 dark:hover:!bg-rose-950/30 disabled:opacity-30"
                />
              </Tooltip>
            </Popconfirm>
          )}
        </Space>
      ),
    },
  ];

  const emptyStateNode = (
    <AdminEmptyState
      icon={<SafetyCertificateOutlined />}
      title={
        error
          ? dict.common.cannotLoadData
          : hasActiveFilters
            ? dict.admin.noResults
            : dict.adminRoles.emptyTitle
      }
      description={dict.adminRoles.emptyDesc}
      action={
        hasActiveFilters ? (
          <Button
            onClick={resetFilters}
            className="!min-h-[40px] sm:!h-9 !rounded-lg text-xs font-medium"
          >
            {dict.admin.resetFilters}
          </Button>
        ) : canCreate ? (
          <Button
            type="primary"
            icon={<PlusOutlined className="text-xs" />}
            onClick={openCreateDrawer}
            className="!min-h-[44px] sm:!min-h-[36px] sm:!h-9 !rounded-lg !border-0 !bg-[#235c52] hover:!bg-[#1b4941] dark:!bg-[#2a6f63] dark:hover:!bg-[#358376] text-xs font-semibold text-white"
          >
            {dict.adminRoles.newRole}
          </Button>
        ) : undefined
      }
    />
  );

  return (
    <div className="w-full min-w-0 max-w-full space-y-4">
      <AdminPageHeader
        title={dict.adminRoles.title}
        subtitle={dict.adminRoles.subtitle}
        count={roles.length}
        countLabel={itemUnit}
        actions={
          <>
            {canCreate && canUpdate && (
              <ImportButton resourceType="roles" resourceLabel={itemUnit} />
            )}
            <RoleExportButton
              filters={{
                search: debouncedSearch || undefined,
                isSystem,
                isActive,
                createdAtFrom,
                createdAtTo,
              }}
            />
            <Button
              icon={<ReloadOutlined className="text-xs" />}
              onClick={() => void mutate()}
              loading={isLoading}
              className="!min-h-[44px] sm:!min-h-[36px] sm:!h-9 !rounded-lg !border-[var(--border-subtle)] !bg-[var(--surface-card)] hover:!bg-[var(--surface-muted)] text-xs font-medium !text-[var(--foreground)]"
            >
              {dict.admin.refresh}
            </Button>
            {canCreate && (
              <Button
                type="primary"
                icon={<PlusOutlined className="text-xs" />}
                onClick={openCreateDrawer}
                className="!min-h-[44px] sm:!min-h-[36px] sm:!h-9 !rounded-lg !border-0 !bg-[#235c52] hover:!bg-[#1b4941] dark:!bg-[#2a6f63] dark:hover:!bg-[#358376] text-xs font-semibold text-white"
              >
                {dict.adminRoles.newRole}
              </Button>
            )}
          </>
        }
      />

      <SecurityNav activeKey="roles" access={access}>
        <AdminFilterBar
          search={{
            value: search,
            onChange: setSearch,
            placeholder: dict.adminRoles.searchPlaceholder,
          }}
          filters={
            <>
              <Select
                placeholder={dict.adminRoles.colScope}
                value={isSystem}
                onChange={(val) => setIsSystem(val)}
                allowClear
                className="w-full sm:w-36 !h-9 text-xs"
                options={[
                  { label: isVi ? "Hệ thống" : "System", value: true },
                  { label: dict.adminRoles.standardBadge, value: false },
                ]}
              />
              <Select
                placeholder={dict.common.status}
                value={isActive}
                onChange={(val) => setIsActive(val)}
                allowClear
                className="w-full sm:w-36 !h-9 text-xs"
                options={[
                  { label: dict.adminUsers.statusActive, value: true },
                  { label: dict.adminUsers.statusInactive, value: false },
                ]}
              />
            </>
          }
          showAdvanced={showAdvanced}
          onToggleAdvanced={() => setShowAdvanced((prev) => !prev)}
          advanced={
            <div className="flex flex-wrap items-center gap-3">
              <div className="flex flex-col gap-1">
                <span className="text-[11px] font-medium text-[var(--text-secondary)]">
                  {dict.adminUsers.colCreatedAt}
                </span>
                <DatePicker.RangePicker
                  placeholder={[
                    isVi ? "Từ ngày tạo" : "Created from",
                    isVi ? "Đến ngày tạo" : "Created to",
                  ]}
                  value={dateRange}
                  onChange={(val) =>
                    setDateRange(
                      val as [dayjs.Dayjs | null, dayjs.Dayjs | null] | null,
                    )
                  }
                  format="DD/MM/YYYY"
                  className="max-w-full !h-9 !rounded-lg !border-[var(--border-subtle)] text-xs"
                />
              </div>
            </div>
          }
          activeFilterChips={activeFilterChips}
          onReset={resetFilters}
          totalText={dict.admin.recordsCount.replace(
            "{count}",
            String(roles.length),
          )}
        />
      </SecurityNav>

      {canDelete && (
        <AdminBulkBar
          count={selectedRowKeys.length}
          itemLabel={itemUnit}
          onClear={() => setSelectedRowKeys([])}
          actions={
            <Popconfirm
              title={dict.adminRoles.deleteConfirmTitle}
              description={
                isVi
                  ? `Bạn có chắc muốn xóa ${selectedRowKeys.length} vai trò đã chọn?`
                  : `Delete ${selectedRowKeys.length} selected roles?`
              }
              onConfirm={() => void handleBatchDelete()}
              okText={dict.common.delete}
              cancelText={dict.common.cancel}
              okButtonProps={{ danger: true }}
            >
              <Button
                danger
                size="small"
                icon={<DeleteOutlined className="text-xs" />}
                loading={deletingMany}
                className="!min-h-[36px] !rounded-lg text-xs font-medium"
              >
                {dict.common.delete}
              </Button>
            </Popconfirm>
          }
        />
      )}

      <AdminDataSurface<RoleProfileMessage>
        loading={isLoading || deleting}
        skeletonRows={5}
        dataSource={roles}
        columns={columns}
        rowKey="id"
        rowSelection={
          canDelete
            ? {
                selectedRowKeys,
                onChange: (keys) => setSelectedRowKeys(keys.map(Number)),
                getCheckboxProps: (record) => ({
                  disabled: record.isSystem || deletingMany,
                }),
              }
            : undefined
        }
        mobileEmpty={emptyStateNode}
        tableLocale={{ emptyText: emptyStateNode }}
        pagination={{
          hasPrev: pageHistory.length > 0,
          hasNext: Boolean(afterCursor),
          onPrev: handlePrev,
          onNext: handleNext,
          count: roles.length,
          currentPage: pageHistory.length + 1,
          itemName: itemUnit,
          isLoading,
        }}
        renderMobileCard={(record) => (
          <div className="space-y-2.5">
            <div className="flex items-start justify-between gap-2">
              <div className="min-w-0 flex-1">
                <div className="flex items-center gap-1.5 flex-wrap">
                  <SafetyCertificateOutlined className="text-xs text-[#235c52] dark:text-[#34d399] shrink-0" />
                  <span className="font-semibold text-sm text-[var(--foreground)] break-words">
                    {record.name}
                  </span>
                </div>
                <span className="inline-flex items-center rounded-md border border-[var(--border-subtle)] bg-[var(--surface-muted)] px-1.5 py-0.5 font-mono text-[11px] font-medium text-[var(--text-secondary)] mt-1">
                  {record.code}
                </span>
              </div>
              <AdminStatusBadge
                tone={record.isActive ? "success" : "danger"}
                label={
                  record.isActive
                    ? dict.adminUsers.statusActive
                    : dict.adminUsers.statusInactive
                }
              />
            </div>

            {record.description && (
              <p className="m-0 text-xs text-[var(--text-secondary)] line-clamp-2">
                {record.description}
              </p>
            )}

            <div className="flex flex-wrap items-center justify-between gap-2 text-[11px] text-[var(--text-secondary)] tabular-nums">
              <AdminStatusBadge
                tone={
                  isAdminRole(record)
                    ? "info"
                    : record.isSystem
                      ? "neutral"
                      : "success"
                }
                label={
                  isAdminRole(record)
                    ? dict.adminRoles.grantAllBadge
                    : record.isSystem
                      ? isVi
                        ? "Hệ thống"
                        : "System"
                      : dict.adminRoles.standardBadge
                }
              />
              <span className="font-mono">
                {record.createdAt
                  ? new Date(record.createdAt).toLocaleDateString(
                      isVi ? "vi-VN" : "en-US",
                    )
                  : "—"}
              </span>
            </div>

            {(canUpdate || canDelete) && (
              <div className="flex flex-wrap items-center gap-2 pt-2 border-t border-[var(--border-subtle)]">
                {canUpdate && (
                  <Button
                    size="small"
                    icon={<EditOutlined className="text-xs" />}
                    disabled={record.isSystem}
                    onClick={() => openEditDrawer(record)}
                    className="!min-h-[44px] px-3 !rounded-lg !border-[var(--border-subtle)] !bg-[var(--surface-card)] !text-[var(--foreground)] text-xs font-medium"
                  >
                    {dict.common.edit}
                  </Button>
                )}
                {canDelete && (
                  <Popconfirm
                    title={dict.adminRoles.deleteConfirmTitle}
                    description={dict.adminRoles.deleteConfirmDesc}
                    onConfirm={() => void handleDelete(record.id)}
                    okText={dict.common.delete}
                    cancelText={dict.common.cancel}
                    okButtonProps={{ danger: true }}
                    disabled={record.isSystem}
                  >
                    <Button
                      danger
                      size="small"
                      disabled={record.isSystem}
                      icon={<DeleteOutlined className="text-xs" />}
                      className="!min-h-[44px] px-3 !rounded-lg text-xs ml-auto"
                    >
                      {dict.common.delete}
                    </Button>
                  </Popconfirm>
                )}
              </div>
            )}
          </div>
        )}
      />

      <AdminFormDrawer
        open={drawerOpen}
        width={460}
        title={editingRole ? dict.adminRoles.editRole : dict.adminRoles.newRole}
        subtitle={
          editingRole
            ? isVi
              ? "Cập nhật tên và mô tả vai trò trong hệ thống."
              : "Update the role name and description."
            : isVi
              ? "Thiết lập nhóm phân quyền người dùng mới."
              : "Set up a new user permission group."
        }
        onClose={closeDrawer}
        onSubmit={() => void handleDrawerSubmit()}
        loading={editingRole ? updating : creating}
        submitDisabled={editingRole ? !canUpdate : !canCreate}
        okText={editingRole ? dict.common.save : dict.common.create}
        cancelText={dict.common.cancel}
      >
        <Form
          form={form}
          layout="vertical"
          initialValues={{ isActive: true }}
          className="space-y-3.5"
        >
          {editingRole && (
            <Form.Item name="id" hidden>
              <InputNumber style={{ width: "100%" }} />
            </Form.Item>
          )}

          <Form.Item
            name="code"
            label={isVi ? "Mã định danh vai trò" : "Role code"}
            rules={[
              {
                required: true,
                message: isVi
                  ? "Vui lòng nhập mã vai trò."
                  : "Please enter a role code.",
              },
              {
                pattern: /^[A-Z_]+$/,
                message: isVi
                  ? "Mã chỉ được chứa chữ cái in hoa và dấu gạch dưới (VD: EDITOR)."
                  : "Use uppercase letters and underscores only (e.g. EDITOR).",
              },
            ]}
            extra={
              <span className="text-[11px] text-[var(--text-secondary)]">
                {editingRole?.isSystem
                  ? isVi
                    ? "Vai trò mặc định không thể đổi mã."
                    : "Built-in role codes cannot be changed."
                  : isVi
                    ? "Chữ in hoa không dấu, ví dụ: EDITOR, MODERATOR, AUTHOR."
                    : "Use uppercase codes, e.g. EDITOR, MODERATOR, AUTHOR."}
              </span>
            }
          >
            <Input
              placeholder="EDITOR"
              disabled={editingRole?.isSystem}
              className="font-mono text-xs"
            />
          </Form.Item>

          <Form.Item
            name="name"
            label={dict.adminRoles.roleNameLabel}
            rules={[
              { required: true, message: dict.adminRoles.roleNameRequired },
            ]}
          >
            <Input placeholder={dict.adminRoles.roleNamePlaceholder} />
          </Form.Item>

          <Form.Item
            name="description"
            label={dict.adminRoles.descriptionLabel}
          >
            <Input.TextArea
              rows={3}
              placeholder={dict.adminRoles.descriptionPlaceholder}
            />
          </Form.Item>

          {editingRole && (
            <div className="flex items-center justify-between gap-3 rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-muted)] p-3.5">
              <div>
                <div className="text-xs font-semibold text-[var(--foreground)]">
                  {isVi ? "Kích hoạt vai trò" : "Active role"}
                </div>
                <div className="text-[11px] text-[var(--text-secondary)]">
                  {isVi
                    ? "Cho phép gán vai trò này cho người dùng."
                    : "Allow this role to be assigned to users."}
                </div>
              </div>
              <Form.Item name="isActive" valuePropName="checked" noStyle>
                <Switch />
              </Form.Item>
            </div>
          )}
        </Form>
      </AdminFormDrawer>
    </div>
  );
}
