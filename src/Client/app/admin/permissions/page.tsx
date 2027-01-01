"use client";

import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { Alert, App, Button, Input, Select, Skeleton } from "antd";
import {
  CheckOutlined, DownOutlined, SafetyCertificateOutlined, SaveOutlined, SearchOutlined,
  TeamOutlined, UndoOutlined, UserOutlined,
} from "@ant-design/icons";
import { AdminEmptyState, AdminPageHeader, AdminStatusBadge } from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import { useCursorFeed } from "@/hooks/useCursorFeed";
import type { ListRolesResponse, ListUsersResponse, RoleProfileMessage, UserProfileMessage } from "@/libs/api";
import { useModulePermissions, useUpsertRolePermissions, useUpsertUserRoles, useUserPermissions } from "@/services/permissionService";
import { ROLES_PATH } from "@/services/roleService";
import { USERS_PATH } from "@/services/userService";
import { ACTION_BITS, canAssignUserRoles, hasPermission } from "../_layout/permissions";
import { SecurityNav } from "../_layout/SecurityNav";
import { useCurrentAdminAccess } from "../_layout/useAdminAccess";
import { canChangeAccount, isAdminRole, userHasAdminRole } from "./adminRole";
import { actionKey, assignedRoles, changedValues, grantableKeys, roleUpdates, savedActions, searchText, type ChangeSet } from "./permissionDraft";
import PermissionMatrix, { actionTitle, moduleTitle } from "./PermissionMatrix";
import styles from "./permissions.module.css";

type Scope = "user" | "role";
type Entry = { id: number; name: string; detail: string; active: boolean };

function Mark({ name, user }: { name: string; user: boolean }) {
  const words = name.split(/\s+/);
  const initials = [words[0], ...(words.length > 1 ? words.slice(-1) : [])].map(w => w[0]).join("").toUpperCase();
  return <span aria-hidden className={styles.mark}>{user ? initials || <UserOutlined /> : <SafetyCertificateOutlined />}</span>;
}

export default function PermissionsPage() {
  const { locale, dict } = useLanguage();
  const vi = locale === "vi";
  const t = (vn: string, en: string) => vi ? vn : en;
  const { message, modal } = App.useApp();
  const router = useRouter();
  const access = useCurrentAdminAccess();
  const canReadUsers = hasPermission(access, "users", ACTION_BITS.read);
  const canUpdate = hasPermission(access, "roles", ACTION_BITS.update);
  const [scope, setScope] = useState<Scope>(canReadUsers ? "user" : "role");
  const [selected, setSelected] = useState<Partial<Record<Scope, number>>>({});
  const [search, setSearch] = useState("");
  const [changes, setChanges] = useState<ChangeSet>({});
  const [review, setReview] = useState(false);
  const [saving, setSaving] = useState(false);
  const userMode = scope === "user";
  const canEdit = userMode ? canAssignUserRoles(access) : canUpdate;

  const userFeed = useCursorFeed<ListUsersResponse, UserProfileMessage>(
    USERS_PATH, { limit: 100 }, "users", userMode && canReadUsers, true,
  );
  const roleFeed = useCursorFeed<ListRolesResponse, RoleProfileMessage>(
    ROLES_PATH, { limit: 100 }, "roles", true, true,
  );
  const users = userFeed.data?.users ?? [];
  const roles = roleFeed.data?.roles ?? [];
  const directory = userMode ? userFeed : roleFeed;
  const entries: Entry[] = userMode ? users.map(u => ({
    id: u.id, name: u.displayName || u.username || "#" + u.id, detail: "@" + u.username, active: u.isActive,
  })) : roles.map(r => ({ id: r.id, name: r.name || "#" + r.id, detail: r.code ?? "", active: r.isActive }));
  const query = searchText(search);
  const matches = query ? entries.filter(entry => searchText(entry.name + " " + entry.detail).includes(query)) : entries;
  const id = selected[scope] ?? entries[0]?.id;
  const current = entries.find(entry => entry.id === id);
  const user = userMode ? users.find(item => item.id === id) : undefined;
  const role = userMode ? undefined : roles.find(item => item.id === id);
  const roleNames = new Map(roles.map(item => [item.id, item.name]));
  const fullAccess = userMode ? userHasAdminRole(user, roles) : isAdminRole(role);
  const userPerms = useUserPermissions(user?.id);
  const rolePerms = useModulePermissions(role?.id);
  const report = userMode ? userPerms : rolePerms;
  const { trigger: updateUser } = useUpsertUserRoles();
  const { trigger: updateRole } = useUpsertRolePermissions();
  const modules = report.data?.modules ?? [];
  const actions = savedActions(modules);
  const grantable = grantableKeys(modules, access);
  const permissions = userMode ? actions : { ...actions, ...changes };
  const assigned = user?.roles ?? [];
  assigned.forEach(item => roleNames.set(item.id, item.name));
  const savedIds = assigned.map(item => item.id);
  const draftIds = assignedRoles(savedIds, changes);
  const roleOptions = roles.map(item => ({
    value: item.id,
    disabled: !access?.grantAllPermissions && isAdminRole(item),
    label: item.name + (isAdminRole(item) ? " · " + dict.adminRoles.grantAllBadge :
      !item.isActive ? " · " + dict.adminUsers.statusInactive : ""),
  }));
  for (const assignedRole of assigned) {
    if (!roles.some(item => item.id === assignedRole.id)) {
      roleOptions.push({ value: assignedRole.id, disabled: false, label: assignedRole.name });
    }
  }

  const total = Object.keys(actions).length;
  const granted = fullAccess ? total : Object.keys(actions).filter(key => permissions[key]).length;
  const dirty = Object.keys(changes).length > 0;
  const accountLocked = userMode && !canChangeAccount(access, user, roles);
  const editable = canEdit && !saving && !accountLocked && (userMode || !fullAccess) && Boolean(current) &&
    !directory.error && !roleFeed.error && !report.error && !roleFeed.isLoading && !!report.data;
  const errors = directory.error || roleFeed.error || report.error;
  const pending = directory.isLoading || roleFeed.isLoading || report.isLoading;
  const prompt = userMode ? dict.adminPermissions.selectUserPlaceholder : dict.adminPermissions.selectRolePlaceholder;
  const searchLabel = userMode ? t("Tìm người dùng", "Find a user") : t("Tìm vai trò", "Find a role");
  const title = userMode ? dict.admin.users : dict.admin.roles;
  const descriptions = new Map<string, string>();
  if (dirty && !userMode) {
    for (const group of modules) {
      for (const action of group.actions ?? []) {
        descriptions.set(actionKey(group.moduleId, action.actionCode),
          moduleTitle(group, vi) + " · " + actionTitle(action, vi));
      }
    }
  }

  useEffect(() => {
    if (!dirty) return;
    const warn = (event: BeforeUnloadEvent) => {
      event.preventDefault();
      event.returnValue = "";
    };
    window.addEventListener("beforeunload", warn);
    return () => window.removeEventListener("beforeunload", warn);
  }, [dirty]);

  function reset() {
    setChanges({});
    setReview(false);
  }

  function navigate(proceed: () => void) {
    if (saving) return;
    if (!dirty) return proceed();
    modal.confirm({
      title: dict.admin.unsavedTitle, content: dict.admin.unsavedDesc,
      okText: dict.admin.discardChanges, cancelText: dict.admin.stayOnPage,
      okButtonProps: { danger: true },
      onOk: () => { reset(); proceed(); },
    });
  }

  function select(next: number) {
    if (next === id) return;
    navigate(() => setSelected({ ...selected, [scope]: next }));
  }

  function edit(next: ChangeSet) {
    if (!editable || !current) return;
    // Pin the target even when the first entry was selected automatically.
    setSelected({ ...selected, [scope]: current.id });
    setChanges(next);
    if (!Object.keys(next).length) setReview(false);
  }

  function editRoles(ids: number[]) {
    const next: ChangeSet = {};
    for (const value of savedIds) if (!ids.includes(value)) next[value] = false;
    for (const value of ids) if (!savedIds.includes(value)) next[value] = true;
    edit(next);
  }

  async function save() {
    if (!dirty || !editable || !current) return;
    setSaving(true);
    try {
      if (userMode) {
        await updateUser({ userId: current.id, roleIds: draftIds });
        await Promise.all([userFeed.mutate(), userPerms.mutate()]);
      } else {
        await updateRole({ roleId: current.id, modules: roleUpdates(modules, changes) });
        await rolePerms.mutate();
      }
      reset();
      message.success(dict.adminPermissions.saveSuccess);
    } catch (error) {
      message.error(error instanceof Error ? error.message : t("Không thể lưu thay đổi.", "Could not save changes."));
    } finally {
      setSaving(false);
    }
  }

  function retry() {
    if (roleFeed.error) void roleFeed.mutate().catch(() => undefined);
    if (userFeed.error) void userFeed.mutate().catch(() => undefined);
    if (report.error) void report.mutate().catch(() => undefined);
  }

  const loadMore = directory.hasMore && (
    <Button type="text" block className="min-h-11! text-primary-ink!" loading={directory.isLoadingMore}
      onClick={directory.loadMore}>{t("Tải thêm", "Load more")}</Button>
  );

  return (
    <div className={styles.page}>
      <AdminPageHeader
        title={t("Quản lý phân quyền", "Access management")}
        subtitle={userMode
          ? t("Gán vai trò và kiểm tra quyền của từng người dùng.", "Assign roles and inspect each user’s access.")
          : t("Cấu hình các thao tác được phép cho từng vai trò.", "Choose which actions each role can perform.")}
        actions={canReadUsers && (
          <div className={styles.segment} role="group" aria-label={dict.adminPermissions.title}>
            {(["user", "role"] as const).map(key => (
              <button key={key} type="button" aria-pressed={scope === key} disabled={saving}
                onClick={() => { if (key !== scope) navigate(() => { setScope(key); setSearch(""); }); }}>
                {key === "user" ? <TeamOutlined /> : <SafetyCertificateOutlined />}
                {key === "user" ? t("Theo người dùng", "By user") : t("Theo vai trò", "By role")}
              </button>
            ))}
          </div>
        )}
      />
      <SecurityNav activeKey="permissions" access={access} onBeforeNavigate={tab => {
        if (tab.key === "permissions" || !dirty) return true;
        navigate(() => router.push(tab.href));
        return false;
      }} />
      {!canEdit && <Alert type="info" showIcon title={dict.admin.readOnlyNotice} />}
      {errors && <Alert type="error" showIcon title={t("Không tải được đầy đủ dữ liệu phân quyền.", "Could not load all permission data.")}
        action={<Button onClick={retry}>{dict.common.retry}</Button>} />}
      <div className={styles.workspace}>
        <aside className={styles.directory} aria-label={title}>
          <div className={styles.desktop}>
            <div className="p-4 pb-3">
              <h2 className="mb-3 flex items-center gap-2 text-base font-bold">{title}
                <span className={styles.count}>{entries.length}{directory.hasMore && "+"}</span>
              </h2>
              <Input allowClear prefix={<SearchOutlined aria-hidden />} placeholder={searchLabel + "…"}
                aria-label={searchLabel} value={search} className={styles.search} onChange={e => setSearch(e.target.value)} />
            </div>
            <div className={styles.list}>
              {directory.isLoading ? <Skeleton active title={false} paragraph={{ rows: 5 }} /> :
                matches.map(item => (
                  <button type="button" key={item.id} aria-pressed={item.id === id}
                    disabled={saving} onClick={() => select(item.id)}>
                    <Mark name={item.name} user={userMode} />
                    <span className="min-w-0 flex-1">
                      <span className="block truncate text-sm font-semibold">{item.name}</span>
                      <span className="mt-0.5 block truncate text-xs text-text-secondary">{item.detail}</span>
                    </span>
                    {item.id === id && <CheckOutlined aria-hidden />}
                  </button>
                ))}
              {!directory.isLoading && !matches.length && <p className="p-3 text-sm text-text-secondary">{dict.admin.noResults}</p>}
              {loadMore}
            </div>
          </div>
          <div className={styles.mobile}>
            <Select
              showSearch={{ filterOption: (input, option) => searchText(String(option?.label)).includes(searchText(input)) }}
              aria-label={prompt} placeholder={prompt} loading={directory.isLoading} disabled={saving}
              className="w-full min-h-11!" value={current?.id} onChange={select}
              options={entries.map(item => ({ value: item.id, label: item.name + " · " + item.detail }))}
            />
            {loadMore}
          </div>
        </aside>
        <div className="min-w-0 space-y-4">
          {current && (
            <section className={styles.summary}>
              <div className={styles.identity}>
                <Mark name={current.name} user={userMode} />
                <div className="min-w-0 flex-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <h2 className="m-0 text-xl font-bold tracking-tight wrap-anywhere">{current.name}</h2>
                    <AdminStatusBadge tone={current.active ? "success" : "neutral"}
                      label={current.active ? dict.adminUsers.statusActive : dict.adminUsers.statusInactive} />
                    {fullAccess && <AdminStatusBadge tone="info" label={dict.adminRoles.grantAllBadge} />}
                  </div>
                  <p className="mt-1 text-sm text-text-secondary wrap-anywhere">{current.detail}</p>
                </div>
                {report.data && !report.error && (
                  <div className={styles.summaryCount}>
                    <span>{!userMode && dirty ? t("Sau khi lưu", "After saving") : t("Quyền được cấp", "Granted permissions")}</span>
                    <strong>{granted} <span>/ {total}</span></strong>
                    <div aria-hidden><span style={{ width: (total ? 100 * granted / total : 0) + "%" }} /></div>
                  </div>
                )}
              </div>
              {userMode && (
                <div className={styles.assignments}>
                  <label htmlFor="permission-roles">{dict.adminUsers.rolesLabel}</label>
                  <Select
                    id="permission-roles" mode="multiple" className="min-h-11! w-full"
                    showSearch={{ filterOption: (input, option) => searchText(String(option?.label)).includes(searchText(input)) }}
                    disabled={!editable} loading={roleFeed.isLoading} options={roleOptions}
                    value={draftIds} onChange={editRoles} placeholder={t("Chưa gán vai trò", "No roles assigned")}
                    maxTagCount={6}
                  />
                  {roleFeed.hasMore && <Button type="link" loading={roleFeed.isLoadingMore}
                    onClick={roleFeed.loadMore}>{t("Tải thêm vai trò", "Load more roles")}</Button>}
                </div>
              )}
              {fullAccess && <p className={styles.note}>{userMode
                ? t("Người dùng đang có toàn quyền hệ thống.", "This user currently has full system access.")
                : t("Vai trò quản trị có toàn quyền hệ thống. Không thể chỉnh từng quyền riêng lẻ.", "Administrators have full access. Individual permissions cannot be edited.")}</p>}
              {canEdit && accountLocked && <p className={styles.note}>{dict.adminUsers.fullAccessRequired}</p>}
              {userMode && dirty && <p className={styles.note}>{t("Bảng bên dưới hiển thị quyền đã lưu. Quyền mới sẽ cập nhật sau khi lưu vai trò.", "The table shows saved access. Save role changes to update it.")}</p>}
            </section>
          )}
          {pending ? <div className={styles.panel + " p-6"}><Skeleton active paragraph={{ rows: 6 }} /></div>
            : current && report.data ? (
              <PermissionMatrix key={scope} modules={modules} roleNames={roleNames}
                userMode={userMode} fullAccess={fullAccess} editable={!userMode && editable}
                permissions={permissions} changes={changes} grantable={grantable}
                onChange={(keys, grant) => edit(changedValues(
                  changes, actions, grant ? keys.filter(key => grantable.has(key)) : keys, grant))} />
            ) : !errors && <div className={styles.panel}><AdminEmptyState icon={<UserOutlined />} title={prompt} /></div>}
        </div>
      </div>

      {dirty && (
        <div className={styles.saveBar} role="region" aria-label={dict.adminPermissions.unsavedNotice}>
          <div className="flex min-w-0 flex-1 flex-wrap items-center justify-between gap-3">
            <button type="button" className={styles.review} aria-expanded={review} onClick={() => setReview(!review)}>
              <span aria-live="polite">{Object.keys(changes).length} {t("thay đổi chưa lưu", "unsaved changes")}</span>
              <DownOutlined rotate={review ? 180 : 0} />
            </button>
            <div className="flex gap-2 max-sm:w-full">
              <Button disabled={saving} icon={<UndoOutlined />} onClick={reset}>{dict.adminPermissions.discard}</Button>
              <Button type="primary" icon={<SaveOutlined />} onClick={save} disabled={!editable} loading={saving}>
                {dict.adminPermissions.savePermissions}
              </Button>
            </div>
          </div>
          {review && (
            <div className={styles.reviewList}>
              <strong>{current?.name}</strong>
              {Object.entries(changes).map(([key, grant]) => (
                <div key={key} className="flex flex-wrap items-center justify-between gap-2 py-1">
                  <span>{userMode ? roleNames.get(Number(key)) || "#" + key : descriptions.get(key)}</span>
                  <AdminStatusBadge tone={grant ? "success" : "danger"} label={grant ? t("Thêm", "Grant") : t("Gỡ", "Remove")} />
                </div>
              ))}
            </div>
          )}
        </div>
      )}
    </div>
  );
}
