"use client";

import { useEffect, useMemo, useState } from "react";
import dayjs from "dayjs";
import {
  App,
  Avatar,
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
  Upload,
  type TableColumnsType,
} from "antd";
import {
  DeleteOutlined,
  EditOutlined,
  MailOutlined,
  PlusOutlined,
  ReloadOutlined,
  UploadOutlined,
  UserOutlined,
} from "@ant-design/icons";
import { ImportButton } from "@/components/admin/ImportButton";
import { UserExportButton } from "@/components/admin/UserExportButton";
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
import { cdnThumbnail } from "@/libs/cdnImage";
import { useLanguage } from "@/contexts/LanguageContext";
import {
  getApiErrorMessage,
  tokenStorage,
  type CreateUserRequest,
  type UpdateUserRequest,
  type UserProfileMessage,
} from "@/libs/api";
import { useUpsertUserRoles } from "@/services/permissionService";
import { useRoles } from "@/services/roleService";
import {
  useCreateUser,
  useDeleteManyUsers,
  useDeleteUser,
  useListUsers,
  useUpdateUser,
} from "@/services/userService";
import { ACTION_BITS, canAssignUserRoles, hasPermission } from "../_layout/permissions";
import { SecurityNav } from "../_layout/SecurityNav";
import { useCurrentAdminAccess } from "../_layout/useAdminAccess";
import { canChangeAccount, isAdminRole } from "../permissions/adminRole";

type UserFormValues = (CreateUserRequest | UpdateUserRequest) & {
  roleIds?: number[];
};

const NAME_IDENTIFIER_CLAIM =
  "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier";
const MAX_AVATAR_SIZE = 2 * 1024 * 1024;

function getCurrentUserIdFromAccessToken(): number | null {
  const token = tokenStorage.getAccessToken();
  if (!token) return null;

  try {
    const payloadPart = token.split(".")[1];
    if (!payloadPart) return null;

    const normalized = payloadPart.replace(/-/g, "+").replace(/_/g, "/");
    const padded = normalized.padEnd(Math.ceil(normalized.length / 4) * 4, "=");
    const payload = JSON.parse(atob(padded)) as Record<string, unknown>;
    const rawUserId =
      payload.nameid ?? payload.sub ?? payload[NAME_IDENTIFIER_CLAIM];
    const userId = Number(rawUserId);

    return Number.isSafeInteger(userId) && userId > 0 ? userId : null;
  } catch {
    return null;
  }
}

export default function UsersPage() {
  const { message } = App.useApp();
  const { locale, dict } = useLanguage();
  const isVi = locale === "vi";
  const access = useCurrentAdminAccess();

  const canCreate = hasPermission(access, "users", ACTION_BITS.create);
  const canUpdate = hasPermission(access, "users", ACTION_BITS.update);
  const canDelete = hasPermission(access, "users", ACTION_BITS.delete);
  const canReadRoles = hasPermission(access, "roles", ACTION_BITS.read);
  const canAssignRoles = canAssignUserRoles(access);

  const [after, setAfter] = useState<string | undefined>();
  const [before, setBefore] = useState<string | undefined>();
  const [pageHistory, setPageHistory] = useState<string[]>([]);
  const [search, setSearch] = useState("");
  const [debouncedSearch, setDebouncedSearch] = useState("");
  const [isActive, setIsActive] = useState<boolean | undefined>(undefined);
  const [selectedRoleIds, setSelectedRoleIds] = useState<number[]>([]);
  const [dateRange, setDateRange] = useState<
    [dayjs.Dayjs | null, dayjs.Dayjs | null] | null
  >(null);
  const [showAdvanced, setShowAdvanced] = useState(false);
  const [currentUserId] = useState(getCurrentUserIdFromAccessToken);
  const [selectedRowKeys, setSelectedRowKeys] = useState<number[]>([]);
  const limit = 50;

  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedSearch(search.trim());
    }, 300);
    return () => clearTimeout(timer);
  }, [search]);

  // Restart paging during render so a new filter is never requested with the old cursor.
  const filterValues = [debouncedSearch, isActive, selectedRoleIds, dateRange];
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

  const { data, isLoading, mutate } = useListUsers({
    search: debouncedSearch || undefined,
    isActive,
    roleIds: selectedRoleIds.length > 0 ? selectedRoleIds : undefined,
    createdAtFrom,
    createdAtTo,
    before,
    after,
    limit,
  });

  const { data: rolesData, isLoading: rolesLoading } = useRoles(
    canReadRoles ? { limit: 100 } : null,
  );
  const [drawerOpen, setDrawerOpen] = useState(false);
  const [editing, setEditing] = useState<UserProfileMessage | null>(null);
  const [avatarFile, setAvatarFile] = useState<File | null>(null);
  const [avatarPreview, setAvatarPreview] = useState<string | null>(null);
  const [form] = Form.useForm<UserFormValues>();

  const { trigger: createTrigger, isMutating: creating } = useCreateUser();
  const { trigger: updateTrigger, isMutating: updating } = useUpdateUser();
  const { trigger: deleteTrigger } = useDeleteUser();
  const { trigger: upsertUserRoles, isMutating: updatingRoles } =
    useUpsertUserRoles();
  const { trigger: deleteManyTrigger, isMutating: deletingMany } =
    useDeleteManyUsers();

  const items = useMemo(() => data?.users ?? [], [data?.users]);
  const roles = useMemo(() => rolesData?.roles ?? [], [rolesData?.roles]);
  const afterCursor = data?.after ?? undefined;
  const isLocked = (user: UserProfileMessage) => !canChangeAccount(access, user, roles);
  const deleteBlockedReason = (user: UserProfileMessage) =>
    user.id === currentUserId
      ? dict.adminUsers.cannotDeleteSelf
      : isLocked(user)
        ? dict.adminUsers.fullAccessRequired
        : undefined;

  const resetFilters = () => {
    setSearch("");
    setDebouncedSearch("");
    setIsActive(undefined);
    setSelectedRoleIds([]);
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

    if (isActive !== undefined) {
      chips.push({
        key: "isActive",
        label: `${dict.adminUsers.filterStatus}: ${
          isActive
            ? dict.adminUsers.statusActive
            : dict.adminUsers.statusInactive
        }`,
        onRemove: () => setIsActive(undefined),
      });
    }

    if (selectedRoleIds.length > 0) {
      const names = selectedRoleIds
        .map((id) => roles.find((r) => r.id === id)?.name || `#${id}`)
        .join(", ");
      chips.push({
        key: "roles",
        label: `${dict.adminUsers.filterRole}: ${names}`,
        onRemove: () => setSelectedRoleIds([]),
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
  }, [dateRange, debouncedSearch, dict, isActive, roles, selectedRoleIds]);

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
    if (editing) {
      form.setFieldsValue({
        id: editing.id,
        email: editing.email,
        username: editing.username,
        displayName: editing.displayName,
        bio: editing.bio ?? "",
        isActive: editing.isActive ?? true,
        roleIds: editing.roles?.map((role) => role.id) ?? [],
      });
    } else {
      form.resetFields();
      form.setFieldsValue({ isActive: true });
    }
  }, [drawerOpen, editing, form]);

  const openCreateDrawer = () => {
    if (!canCreate) return;
    setEditing(null);
    setAvatarFile(null);
    setAvatarPreview(null);
    form.resetFields();
    form.setFieldsValue({ isActive: true });
    setDrawerOpen(true);
  };

  const openEditDrawer = (item: UserProfileMessage) => {
    if (!canUpdate || isLocked(item)) return;
    setEditing(item);
    setAvatarFile(null);
    setAvatarPreview(item.avatarUrl || null);
    form.setFieldsValue({
      id: item.id,
      email: item.email,
      username: item.username,
      displayName: item.displayName,
      bio: item.bio ?? "",
      isActive: item.isActive ?? true,
      roleIds: item.roles?.map((role) => role.id) ?? [],
    });
    setDrawerOpen(true);
  };

  const closeDrawer = () => {
    setDrawerOpen(false);
    setAvatarFile(null);
    setAvatarPreview(null);
    form.resetFields();
    setEditing(null);
  };

  const handleDrawerSubmit = async () => {
    if (editing ? !canUpdate : !canCreate) return;
    try {
      const values = await form.validateFields();
      const { roleIds = [], ...userValues } = values;
      let avatarPayload: Pick<
        CreateUserRequest,
        "avatarFileContent" | "avatarFileName" | "avatarMimeType"
      > = {};

      if (avatarFile) {
        const unreadableMsg = isVi
          ? "Không thể đọc ảnh đại diện"
          : "Unable to read avatar image";
        const avatarFileContent = await new Promise<string>((resolve, reject) => {
          const reader = new FileReader();
          reader.onload = () => {
            const result =
              typeof reader.result === "string" ? reader.result : "";
            const base64 = result.split(",", 2)[1];
            if (base64) resolve(base64);
            else reject(new Error(unreadableMsg));
          };
          reader.onerror = () =>
            reject(reader.error ?? new Error(unreadableMsg));
          reader.readAsDataURL(avatarFile);
        });

        avatarPayload = {
          avatarFileContent,
          avatarFileName: avatarFile.name,
          avatarMimeType: avatarFile.type || "application/octet-stream",
        };
      }

      if (editing) {
        await updateTrigger({
          ...(userValues as UpdateUserRequest),
          id: editing.id,
          ...avatarPayload,
        });
        if (canAssignRoles) {
          await upsertUserRoles({ userId: editing.id, roleIds });
        }
        message.success(dict.adminUsers.updateSuccess);
      } else {
        const createdUser = await createTrigger({
          ...(userValues as CreateUserRequest),
          ...avatarPayload,
        });
        try {
          if (canAssignRoles && roleIds.length > 0) {
            await upsertUserRoles({ userId: createdUser.id, roleIds });
          }
          message.success(dict.adminUsers.createSuccess);
        } catch (err) {
          // The account exists by now, so sending the form again would only fail.
          message.warning(`${dict.adminUsers.createdWithoutRoles} ${getApiErrorMessage(err, dict.common.errorOccurred)}`);
        }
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
    if (id === currentUserId) {
      message.warning(dict.adminUsers.cannotDeleteSelf);
      return;
    }

    try {
      await deleteTrigger(id);
      message.success(dict.adminUsers.deleteSuccess);
      setSelectedRowKeys((prev) => prev.filter((k) => k !== id));
      void mutate();
    } catch (err) {
      message.error(getApiErrorMessage(err, dict.common.errorOccurred));
    }
  };

  const handleBatchDelete = async () => {
    if (!canDelete || selectedRowKeys.length === 0) return;
    if (currentUserId != null && selectedRowKeys.includes(currentUserId)) {
      message.warning(dict.adminUsers.cannotDeleteSelf);
      return;
    }

    try {
      const r = await deleteManyTrigger(selectedRowKeys);
      message.success(
        isVi
          ? `Đã xóa ${r.deletedCount} người dùng.`
          : `Deleted ${r.deletedCount} users.`,
      );
      setSelectedRowKeys([]);
      void mutate();
    } catch (err) {
      message.error(getApiErrorMessage(err, dict.common.errorOccurred));
    }
  };

  const itemUnit = isVi ? "người dùng" : "users";
  const hasActiveFilters = activeFilterChips.length > 0;

  const columns: TableColumnsType<UserProfileMessage> = [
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
      title: dict.adminUsers.colUser,
      key: "user",
      render: (_value, r) => {
        const isCurrentUser = r.id === currentUserId;
        return (
          <div className="flex items-center gap-2.5 min-w-0">
            <Avatar
              src={cdnThumbnail(r.avatarUrl)}
              icon={<UserOutlined />}
              size={34}
              className="bg-[#235c52] dark:bg-[#2a6f63] text-white shrink-0 text-xs font-semibold"
            >
              {r.displayName?.[0]?.toUpperCase() || "U"}
            </Avatar>
            <div className="min-w-0 flex flex-col">
              <div className="flex items-center gap-1.5 flex-wrap">
                <span className="font-semibold text-[var(--foreground)] text-[13px] leading-tight truncate">
                  {r.displayName}
                </span>
                {isCurrentUser && (
                  <AdminStatusBadge
                    tone="info"
                    label={dict.adminUsers.selfAccountBadge}
                  />
                )}
              </div>
              <span className="text-[11px] text-[var(--text-secondary)] font-mono truncate">
                @{r.username}
              </span>
            </div>
          </div>
        );
      },
    },
    {
      title: dict.adminUsers.emailLabel,
      dataIndex: "email",
      key: "email",
      render: (email: string) => (
        <span className="text-xs font-mono text-[var(--text-secondary)] inline-flex items-center gap-1.5 truncate">
          <MailOutlined className="text-[11px]" />
          <span>{email}</span>
        </span>
      ),
    },
    {
      title: dict.adminUsers.colRoles,
      dataIndex: "roles",
      key: "roles",
      width: 180,
      render: (userRoles: { id: number; name: string }[]) => {
        if (!userRoles || userRoles.length === 0) {
          return (
            <span className="text-xs text-[var(--text-secondary)]">—</span>
          );
        }
        return (
          <Space wrap size={[4, 4]}>
            {userRoles.map((role) => (
              <span
                key={role.id}
                className="inline-flex items-center rounded-md border border-[var(--border-subtle)] bg-[var(--surface-muted)] px-2 py-0.5 text-[11px] font-medium text-[var(--foreground)]"
              >
                {role.name}
              </span>
            ))}
          </Space>
        );
      },
    },
    {
      title: dict.adminUsers.colStatus,
      dataIndex: "isActive",
      key: "isActive",
      width: 130,
      render: (v: boolean) => (
        <AdminStatusBadge
          tone={v ? "success" : "danger"}
          label={
            v ? dict.adminUsers.statusActive : dict.adminUsers.statusInactive
          }
        />
      ),
    },
    {
      title: dict.adminUsers.colCreatedAt,
      dataIndex: "createdAt",
      key: "createdAt",
      width: 130,
      render: (d: string) => (
        <span className="text-xs text-[var(--text-secondary)] font-mono tabular-nums">
          {d
            ? new Date(d).toLocaleDateString(isVi ? "vi-VN" : "en-US")
            : "—"}
        </span>
      ),
    },
    {
      title: dict.common.actions,
      key: "actions",
      width: 110,
      align: "right",
      render: (_value, r) => {
        const locked = isLocked(r);
        const blockedReason = deleteBlockedReason(r);

        return (
          <Space size={4}>
            {canUpdate && (
              <Tooltip title={locked ? dict.adminUsers.fullAccessRequired : dict.common.edit}>
                <Button
                  type="text"
                  size="small"
                  disabled={locked}
                  icon={<EditOutlined className="text-xs" />}
                  onClick={() => openEditDrawer(r)}
                  aria-label={dict.common.edit}
                  className="!min-w-[36px] !min-h-[36px] !w-9 !h-9 rounded-lg text-[var(--text-secondary)] hover:!text-[#235c52] dark:hover:!text-[#34d399] hover:!bg-[var(--primary-light)]"
                />
              </Tooltip>
            )}
            {canDelete &&
              (blockedReason ? (
                <Tooltip title={blockedReason}>
                  <Button
                    type="text"
                    size="small"
                    danger
                    disabled
                    icon={<DeleteOutlined className="text-xs" />}
                    aria-label={blockedReason}
                    className="!min-w-[36px] !min-h-[36px] !w-9 !h-9 rounded-lg"
                  />
                </Tooltip>
              ) : (
                <Popconfirm
                  title={dict.adminUsers.deleteConfirmTitle}
                  description={dict.adminUsers.deleteConfirmDesc}
                  onConfirm={() => void handleDelete(r.id)}
                  okText={dict.common.delete}
                  cancelText={dict.common.cancel}
                  okButtonProps={{ danger: true }}
                >
                  <Tooltip title={dict.common.delete}>
                    <Button
                      type="text"
                      size="small"
                      danger
                      icon={<DeleteOutlined className="text-xs" />}
                      aria-label={dict.common.delete}
                      className="!min-w-[36px] !min-h-[36px] !w-9 !h-9 rounded-lg hover:!bg-rose-50 dark:hover:!bg-rose-950/30"
                    />
                  </Tooltip>
                </Popconfirm>
              ))}
          </Space>
        );
      },
    },
  ];

  const emptyStateNode = (
    <AdminEmptyState
      icon={<UserOutlined />}
      title={hasActiveFilters ? dict.admin.noResults : dict.adminUsers.emptyTitle}
      description={dict.adminUsers.emptyDesc}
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
            {dict.adminUsers.newUser}
          </Button>
        ) : undefined
      }
    />
  );

  return (
    <div className="w-full min-w-0 max-w-full space-y-4">
      <AdminPageHeader
        title={dict.adminUsers.title}
        subtitle={dict.adminUsers.subtitle}
        count={items.length}
        countLabel={itemUnit}
        actions={
          <>
            {canCreate && canUpdate && (
              <ImportButton resourceType="users" resourceLabel={itemUnit} />
            )}
            <UserExportButton
              filters={{
                search: debouncedSearch || undefined,
                isActive,
                roleIds:
                  selectedRoleIds.length > 0 ? selectedRoleIds : undefined,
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
                {dict.adminUsers.newUser}
              </Button>
            )}
          </>
        }
      />

      <SecurityNav activeKey="users" access={access}>
        <AdminFilterBar
          search={{
            value: search,
            onChange: setSearch,
            placeholder: dict.adminUsers.searchPlaceholder,
          }}
          filters={
            <>
              <Select
                placeholder={dict.adminUsers.filterStatus}
                value={isActive}
                onChange={(val) => setIsActive(val)}
                allowClear
                className="w-full sm:w-36 !h-9 text-xs"
                options={[
                  { label: dict.adminUsers.statusActive, value: true },
                  { label: dict.adminUsers.statusInactive, value: false },
                ]}
              />
              {canReadRoles && (
                <Select
                  mode="multiple"
                  maxTagCount="responsive"
                  placeholder={dict.adminUsers.filterRole}
                  value={selectedRoleIds}
                  onChange={(val) => setSelectedRoleIds(val)}
                  allowClear
                  loading={rolesLoading}
                  className="w-full sm:min-w-[190px] sm:max-w-xs text-xs"
                  options={roles.map((r) => ({
                    label: r.name,
                    value: r.id,
                  }))}
                />
              )}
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
            String(items.length),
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
              title={dict.adminUsers.deleteConfirmTitle}
              description={
                isVi
                  ? `Bạn có chắc muốn xóa ${selectedRowKeys.length} người dùng đã chọn?`
                  : `Delete ${selectedRowKeys.length} selected users?`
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

      <AdminDataSurface<UserProfileMessage>
        loading={isLoading}
        skeletonRows={7}
        dataSource={items}
        columns={columns}
        rowKey="id"
        rowSelection={
          canDelete
            ? {
                selectedRowKeys,
                onChange: (keys) => setSelectedRowKeys(keys.map(Number)),
                getCheckboxProps: (record) => ({
                  disabled: Boolean(deleteBlockedReason(record)),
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
          count: items.length,
          currentPage: pageHistory.length + 1,
          itemName: itemUnit,
          isLoading,
        }}
        renderMobileCard={(record) => {
          const isCurrentUser = record.id === currentUserId;
          const locked = isLocked(record);
          const blockedReason = deleteBlockedReason(record);
          return (
            <div className="space-y-2.5">
              <div className="flex items-start justify-between gap-2">
                <div className="flex items-center gap-2.5 min-w-0">
                  <Avatar
                    src={cdnThumbnail(record.avatarUrl)}
                    icon={<UserOutlined />}
                    size={36}
                    className="bg-[#235c52] dark:bg-[#2a6f63] text-white shrink-0 text-xs font-semibold"
                  >
                    {record.displayName?.[0]?.toUpperCase() || "U"}
                  </Avatar>
                  <div className="min-w-0">
                    <div className="font-semibold text-sm text-[var(--foreground)] truncate">
                      {record.displayName}
                    </div>
                    <div className="text-[11px] font-mono text-[var(--text-secondary)] truncate">
                      @{record.username}
                    </div>
                  </div>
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

              <div className="flex flex-wrap items-center gap-1.5 text-xs text-[var(--text-secondary)]">
                <span className="inline-flex items-center gap-1 font-mono truncate max-w-full">
                  <MailOutlined className="text-[11px]" />
                  <span className="truncate">{record.email}</span>
                </span>
                {isCurrentUser && (
                  <AdminStatusBadge
                    tone="info"
                    label={dict.adminUsers.selfAccountBadge}
                  />
                )}
              </div>

              {record.roles && record.roles.length > 0 && (
                <div className="flex flex-wrap gap-1.5">
                  {record.roles.map((role) => (
                    <span
                      key={role.id}
                      className="inline-flex items-center rounded-md border border-[var(--border-subtle)] bg-[var(--surface-muted)] px-2 py-0.5 text-[11px] font-medium text-[var(--foreground)]"
                    >
                      {role.name}
                    </span>
                  ))}
                </div>
              )}

              <div className="flex items-center justify-between text-[11px] text-[var(--text-secondary)] font-mono tabular-nums">
                <span>#{record.id}</span>
                <span>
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
                      disabled={locked}
                      icon={<EditOutlined className="text-xs" />}
                      onClick={() => openEditDrawer(record)}
                      className="!min-h-[44px] px-3 !rounded-lg !border-[var(--border-subtle)] !bg-[var(--surface-card)] !text-[var(--foreground)] text-xs font-medium"
                    >
                      {dict.common.edit}
                    </Button>
                  )}
                  {canDelete &&
                    (blockedReason ? (
                      <Tooltip title={blockedReason}>
                        <Button
                          danger
                          disabled
                          size="small"
                          icon={<DeleteOutlined className="text-xs" />}
                          className="!min-h-[44px] px-3 !rounded-lg text-xs ml-auto"
                        >
                          {dict.common.delete}
                        </Button>
                      </Tooltip>
                    ) : (
                      <Popconfirm
                        title={dict.adminUsers.deleteConfirmTitle}
                        description={dict.adminUsers.deleteConfirmDesc}
                        onConfirm={() => void handleDelete(record.id)}
                        okText={dict.common.delete}
                        cancelText={dict.common.cancel}
                        okButtonProps={{ danger: true }}
                      >
                        <Button
                          danger
                          size="small"
                          icon={<DeleteOutlined className="text-xs" />}
                          className="!min-h-[44px] px-3 !rounded-lg text-xs ml-auto"
                        >
                          {dict.common.delete}
                        </Button>
                      </Popconfirm>
                    ))}
                </div>
              )}
            </div>
          );
        }}
      />

      <AdminFormDrawer
        open={drawerOpen}
        width={520}
        title={editing ? dict.adminUsers.editUser : dict.adminUsers.newUser}
        subtitle={
          editing
            ? isVi
              ? "Cập nhật hồ sơ, vai trò và trạng thái tài khoản."
              : "Update profile, roles, and account status."
            : isVi
              ? "Cấp tài khoản tác giả hoặc quản trị viên mới."
              : "Create a new author or administrator account."
        }
        onClose={closeDrawer}
        onSubmit={() => void handleDrawerSubmit()}
        loading={editing ? updating || updatingRoles : creating || updatingRoles}
        submitDisabled={editing ? !canUpdate : !canCreate}
        okText={editing ? dict.common.save : dict.common.create}
        cancelText={dict.common.cancel}
      >
        <Form
          form={form}
          layout="vertical"
          initialValues={{ isActive: true }}
          className="space-y-3.5"
        >
          {editing && (
            <Form.Item name="id" hidden>
              <InputNumber className="w-full" />
            </Form.Item>
          )}

          <div className="flex items-center gap-4 p-3.5 rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-muted)]">
            <Avatar
              src={cdnThumbnail(avatarPreview)}
              icon={<UserOutlined />}
              size={52}
              className="bg-[var(--primary-light)] text-[#235c52] dark:text-[#34d399] border border-[var(--border-subtle)] shrink-0"
            />
            <div className="min-w-0 flex-1">
              <div className="text-xs font-semibold text-[var(--foreground)]">
                {dict.adminUsers.avatarLabel}
              </div>
              <div className="text-[11px] text-[var(--text-secondary)] mb-2">
                {isVi
                  ? "Hỗ trợ JPG, PNG, WebP tối đa 2MB"
                  : "JPG, PNG, WebP up to 2MB"}
              </div>
              <Upload
                accept="image/*"
                showUploadList={false}
                beforeUpload={(file) => {
                  if (file.size > MAX_AVATAR_SIZE) {
                    message.error(
                      isVi
                        ? "Ảnh đại diện không được vượt quá 2MB"
                        : "Avatar must not exceed 2MB",
                    );
                    return Upload.LIST_IGNORE;
                  }
                  if (!file.type.startsWith("image/")) {
                    message.error(
                      isVi
                        ? "Vui lòng chọn một file ảnh"
                        : "Please select an image file",
                    );
                    return Upload.LIST_IGNORE;
                  }

                  setAvatarFile(file);
                  const reader = new FileReader();
                  reader.onload = () => {
                    setAvatarPreview(
                      typeof reader.result === "string" ? reader.result : null,
                    );
                  };
                  reader.readAsDataURL(file);
                  return false;
                }}
              >
                <Button
                  size="small"
                  icon={<UploadOutlined className="text-xs" />}
                  className="!min-h-[36px] !rounded-lg text-xs font-medium"
                >
                  {avatarFile || avatarPreview
                    ? isVi
                      ? "Thay đổi ảnh"
                      : "Change image"
                    : dict.adminUsers.uploadAvatar}
                </Button>
              </Upload>
              {avatarFile && (
                <div className="mt-1 max-w-64 truncate text-[11px] text-[#235c52] dark:text-[#34d399] font-medium">
                  {avatarFile.name}
                </div>
              )}
            </div>
          </div>

          <Form.Item
            name="email"
            label={dict.adminUsers.emailLabel}
            rules={[
              { required: true, message: dict.adminUsers.emailRequired },
              { type: "email", message: dict.adminUsers.emailInvalid },
            ]}
          >
            <Input placeholder={dict.adminUsers.emailPlaceholder} />
          </Form.Item>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <Form.Item
              name="username"
              label={dict.adminUsers.usernameLabel}
              rules={[
                { required: true, message: dict.adminUsers.usernameRequired },
              ]}
            >
              <Input
                placeholder={dict.adminUsers.usernamePlaceholder}
                className="font-mono text-xs"
              />
            </Form.Item>

            <Form.Item
              name="displayName"
              label={dict.adminUsers.fullNameLabel}
              rules={[
                {
                  required: true,
                  message: isVi
                    ? "Vui lòng nhập họ và tên."
                    : "Please enter full name.",
                },
              ]}
            >
              <Input placeholder={dict.adminUsers.fullNamePlaceholder} />
            </Form.Item>
          </div>

          {canReadRoles && (
            <Form.Item
              name="roleIds"
              label={dict.adminUsers.rolesLabel}
              extra={
                <span className="text-[11px] text-[var(--text-secondary)]">
                  {isVi
                    ? "Có thể chọn nhiều vai trò cho một người dùng."
                    : "You can assign multiple roles to a user."}
                </span>
              }
            >
              <Select
                mode="multiple"
                allowClear
                showSearch
                loading={rolesLoading}
                disabled={!canAssignRoles}
                placeholder={dict.adminUsers.rolesPlaceholder}
                optionFilterProp="label"
                maxTagCount="responsive"
                options={roles.map((role) => ({
                  value: role.id,
                  disabled: !access?.grantAllPermissions && isAdminRole(role),
                  label: `${role.name} (${role.code})`,
                }))}
              />
            </Form.Item>
          )}

          {!editing && (
            <Form.Item
              name="password"
              label={dict.adminUsers.passwordLabel}
              rules={[
                { required: true, message: dict.adminUsers.passwordRequired },
                {
                  min: 6,
                  message: isVi
                    ? "Mật khẩu tối thiểu 6 ký tự."
                    : "Password must be at least 6 characters.",
                },
              ]}
              extra={
                <span className="text-[11px] text-[var(--text-secondary)]">
                  {isVi
                    ? "Tối thiểu 6 ký tự."
                    : "At least 6 characters."}
                </span>
              }
            >
              <Input.Password placeholder="••••••••" />
            </Form.Item>
          )}

          <Form.Item name="bio" label={dict.adminSettings.bioLabel}>
            <Input.TextArea
              rows={2}
              placeholder={
                isVi
                  ? "Giới thiệu ngắn về chuyên môn và kinh nghiệm..."
                  : "Short bio about expertise and background..."
              }
            />
          </Form.Item>

          {editing && (
            <div className="flex items-center justify-between gap-3 rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-muted)] p-3.5">
              <div>
                <div className="text-xs font-semibold text-[var(--foreground)]">
                  {dict.adminUsers.activeLabel}
                </div>
                <div className="text-[11px] text-[var(--text-secondary)]">
                  {isVi
                    ? "Cho phép người dùng đăng nhập và thao tác trên hệ thống."
                    : "Allow this user to sign in and access the workspace."}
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
