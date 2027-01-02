import { useState } from "react";
import { Button, Checkbox, Input, Tooltip } from "antd";
import {
  BellOutlined, BranchesOutlined, CheckOutlined, CommentOutlined, FileTextOutlined,
  FolderOutlined, KeyOutlined, LinkOutlined, MinusOutlined, PictureOutlined, SafetyCertificateOutlined,
  SearchOutlined, SettingOutlined, StopOutlined, TagOutlined, UserOutlined,
} from "@ant-design/icons";
import type { ModulePermissionDto } from "@/libs/api";
import { AdminEmptyState } from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import { actionKey, searchText, type ChangeSet } from "./permissionDraft";
import styles from "./permissions.module.css";

const ENGLISH_MODULES: Record<string, { name: string; description: string }> = {
  posts: {
    name: "Posts",
    description: "Create, edit, publish, and manage posts",
  },
  categories: {
    name: "Categories",
    description: "Manage categories and their hierarchy",
  },
  tags: { name: "Tags", description: "Manage post tags and keywords" },
  series: {
    name: "Series",
    description: "Manage article series and reading paths",
  },
  media: {
    name: "Media Library",
    description: "Upload and manage images and files",
  },
  comments: {
    name: "Comments",
    description: "Review, approve, and delete reader comments",
  },
  users: {
    name: "Users",
    description: "Manage administrator and author accounts",
  },
  roles: {
    name: "Roles & Permissions",
    description: "Manage roles and permission matrices",
  },
  notifications: {
    name: "Notifications",
    description: "Manage newsletter and Telegram notifications",
  },
  short_links: {
    name: "Short Links",
    description: "Create and manage short links and see their statistics",
  },
  settings: {
    name: "System Settings",
    description: "Manage system, SEO, and application settings",
  },
};

function renderModuleIcon(moduleCode: string): React.ReactNode {
  switch (moduleCode.toLowerCase()) {
    case "posts":
      return <FileTextOutlined />;
    case "categories":
      return <FolderOutlined />;
    case "tags":
      return <TagOutlined />;
    case "series":
      return <BranchesOutlined />;
    case "media":
      return <PictureOutlined />;
    case "comments":
      return <CommentOutlined />;
    case "users":
      return <UserOutlined />;
    case "roles":
      return <SafetyCertificateOutlined />;
    case "notifications":
      return <BellOutlined />;
    case "short_links":
      return <LinkOutlined />;
    case "settings":
      return <SettingOutlined />;
    default:
      return <KeyOutlined />;
  }
}

const names: Record<number, [string, string]> = {
  1: ["Xem", "Read"], 2: ["Tạo", "Create"], 4: ["Sửa", "Edit"],
  8: ["Xóa", "Delete"], 16: ["Xuất bản", "Publish"],
};

export function moduleTitle(module: ModulePermissionDto, vi: boolean) {
  return (!vi && ENGLISH_MODULES[module.moduleCode.toLowerCase()]?.name) || module.moduleName || module.moduleCode;
}

export function actionTitle(action: ModulePermissionDto["actions"][number], vi: boolean) {
  return names[action.actionBitValue]?.[vi ? 0 : 1] || action.actionName || action.actionCode;
}

type MatrixProps = {
  modules: ModulePermissionDto[];
  roleNames: Map<number, string>;
  userMode: boolean;
  editable: boolean;
  fullAccess: boolean;
  permissions: ChangeSet;
  changes: ChangeSet;
  grantable: Set<string>;
  onChange: (keys: string[], grant: boolean) => void;
};

export default function PermissionMatrix({
  modules, roleNames, userMode, editable, fullAccess, permissions, changes, grantable, onChange,
}: MatrixProps) {
  const { locale, dict } = useLanguage();
  const vi = locale === "vi";
  const t = (vn: string, en: string) => vi ? vn : en;
  const [search, setSearch] = useState("");
  const [sources, setSources] = useState(false);
  const query = searchText(search);
  const description = (module: ModulePermissionDto) =>
    (!vi && ENGLISH_MODULES[module.moduleCode.toLowerCase()]?.description) || module.moduleDescription || "";
  const filtered = modules.filter(m =>
    searchText([m.moduleCode, moduleTitle(m, vi), description(m)].join(" ")).includes(query),
  );
  const columns = Array.from(new Map(modules.flatMap(m => (m.actions ?? []).map(a => [a.actionCode, a] as const))).values())
    .sort((a, b) => a.actionBitValue - b.actionBitValue);
  const keysFor = (m: ModulePermissionDto) => (m.actions ?? []).map(a => actionKey(m.moduleId, a.actionCode));
  const visible = filtered.flatMap(keysFor);
  const granted = (key: string) => fullAccess || Boolean(permissions[key]);
  const canSelect = (key: string) => grantable.has(key) && !granted(key);
  const toggleGroup = (keys: string[], label: string) => {
    const count = keys.filter(granted).length;
    return (
      <Checkbox
        checked={count > 0 && !keys.some(canSelect)}
        indeterminate={count > 0 && count < keys.length}
        disabled={!count && !keys.some(canSelect)} aria-label={label}
        onChange={event => onChange(keys, event.target.checked)}
      />
    );
  };
  const viewOptions = [t("Thao tác", "Actions"), t("Nguồn cấp quyền", "Granting roles")];

  return (
    <section className={styles.panel} aria-label={dict.adminPermissions.title}>
      <div className={styles.toolbar}>
        <div className="flex flex-wrap items-center gap-2">
          <h2 className="m-0 text-lg font-bold tracking-tight">
            {userMode ? t("Quyền hiện tại", "Current permissions") : t("Quyền theo chức năng", "Module permissions")}
          </h2>
          <span className="text-[13px] text-text-secondary tabular-nums">
            {query ? filtered.length + "/" : ""}{modules.length} {t("nhóm", "modules")}
          </span>
        </div>
        <Input
          className={styles.search} prefix={<SearchOutlined aria-hidden />} allowClear
          aria-label={t("Tìm chức năng", "Find a module")}
          placeholder={t("Tìm chức năng…", "Find a module…")}
          value={search} onChange={event => setSearch(event.target.value)}
        />
      </div>
      {(userMode || editable) && (
        <div className={styles.tools}>
          {userMode ? (
            <div className={styles.segment} role="group" aria-label={t("Cách xem quyền", "View permissions by")}>
              {viewOptions.map((label, index) => (
                <button type="button" key={label} aria-pressed={sources === Boolean(index)}
                  onClick={() => setSources(Boolean(index))}>{label}</button>
              ))}
            </div>
          ) : (
            <span className="text-[13px] text-text-secondary">
              {query ? t("Áp dụng cho các nhóm đang hiển thị", "Applies to visible modules")
                : t("Chọn theo hàng, cột hoặc từng quyền", "Select a row, column or individual permission")}
            </span>
          )}
          {editable && (
            <div className="flex flex-wrap gap-x-4">
              <button className={styles.textButton} type="button" disabled={!visible.some(canSelect)}
                onClick={() => onChange(visible, true)}>{dict.adminPermissions.selectAll}</button>
              <button className={styles.textButton} type="button" disabled={!visible.some(granted)}
                onClick={() => onChange(visible, false)}>{dict.adminPermissions.clearAll}</button>
            </div>
          )}
          {userMode && !sources && (
            <div className="flex items-center gap-3 text-xs text-text-secondary">
              <span className="inline-flex items-center gap-1.5"><CheckOutlined className="text-primary-ink" />{t("Được cấp", "Granted")}</span>
              <span className="inline-flex items-center gap-1.5"><MinusOutlined />{t("Chưa cấp", "Not granted")}</span>
            </div>
          )}
        </div>
      )}

      {!filtered.length ? (
        <AdminEmptyState icon={<SearchOutlined />} title={query ? dict.admin.noResults : t("Chưa có chức năng", "No modules available")}
          action={query ? <Button onClick={() => setSearch("")}>{dict.admin.resetFilters}</Button> : undefined} />
      ) : (
        <div className={styles.scroll}>
          <table className={styles.table} aria-label={dict.adminPermissions.title}>
            <thead>
              <tr>
                <th scope="col">{t("Chức năng", "Module")}</th>
                {sources ? <th scope="col">{t("Vai trò cấp quyền", "Granting roles")}</th> :
                  columns.map(action => {
                    const label = actionTitle(action, vi);
                    const keys = filtered.flatMap(m => (m.actions ?? []).filter(a => a.actionCode === action.actionCode)
                      .map(a => actionKey(m.moduleId, a.actionCode)));
                    return (
                      <th scope="col" key={action.actionCode}>
                        <div className="flex items-center justify-center gap-1.5">
                          {editable && toggleGroup(keys, t("Chọn cả cột ", "Select column ") + label)}
                          {label}
                        </div>
                      </th>
                    );
                  })}
              </tr>
            </thead>
            <tbody>
              {filtered.map(m => {
                const label = moduleTitle(m, vi);
                const keys = keysFor(m);
                const count = keys.filter(granted).length;
                const changed = !userMode && keys.some(key => key in changes);
                return (
                  <tr key={m.moduleId} className={changed ? styles.edited : undefined}>
                    <th scope="row">
                      <div className="flex items-center gap-3">
                        {editable && toggleGroup(keys, t("Chọn cả nhóm ", "Select module ") + label)}
                        <span className={styles.moduleIcon}>{renderModuleIcon(m.moduleCode)}</span>
                        <div className="min-w-0">
                          <Tooltip title={description(m)} placement="topLeft">
                            <span className="text-sm font-semibold text-foreground wrap-anywhere">{label}</span>
                          </Tooltip>
                          <span className="mt-0.5 block text-xs font-normal text-text-secondary tabular-nums">
                            {count}/{keys.length} {t("quyền", "permissions")}
                          </span>
                        </div>
                      </div>
                    </th>
                    {sources ? (
                      <td className={styles.sources}>
                        {m.grantingRoleIds?.length ? m.grantingRoleIds.map(id =>
                          <span key={id} className={styles.roleTag}>{roleNames.get(id) || "#" + id}</span>
                        ) : <span className="text-text-secondary">{t("Chưa có vai trò cấp quyền", "No granting roles")}</span>}
                      </td>
                    ) : columns.map(column => {
                      const code = column.actionCode;
                      const key = actionKey(m.moduleId, code);
                      const action = m.actions?.find(a => a.actionCode === code);
                      const name = actionTitle(column, vi);
                      const checked = granted(key);
                      const changedCell = !userMode && key in changes;
                      const status = !action ? t("Không áp dụng", "Not applicable") :
                        checked ? t("Được cấp", "Granted") : t("Chưa cấp", "Not granted");
                      return (
                        <td key={code} className={changedCell ? styles.changedCell : undefined}>
                          <div className={styles.cell}>
                            <span className={styles.mobileLabel}>{name}</span>
                            {!action ? (
                              <Tooltip title={status}>
                                <span className={styles.no} role="img" aria-label={status}><StopOutlined /></span>
                              </Tooltip>
                            ) : editable ? (
                              <Tooltip title={checked || canSelect(key) ? undefined
                                : t("Bạn không có quyền này nên không cấp được.", "You do not have this permission, so you cannot give it.")}>
                                <Checkbox aria-label={label + " · " + name} checked={checked} disabled={!checked && !canSelect(key)}
                                  onChange={e => onChange([key], e.target.checked)} />
                              </Tooltip>
                            ) : (
                              <span className={checked ? styles.yes : styles.no} role="img" aria-label={status}>
                                {checked ? <CheckOutlined /> : <MinusOutlined />}
                              </span>
                            )}
                          </div>
                        </td>
                      );
                    })}
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}
