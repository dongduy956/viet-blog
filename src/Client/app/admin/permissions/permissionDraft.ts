import type { ModulePermissionDto } from "@/libs/api";
import { hasPermission, type AdminAccess } from "../_layout/permissions";

export type ChangeSet = Record<string, boolean>;

export function actionKey(moduleId: number, actionCode: string) {
  return `${moduleId}/${actionCode}`;
}

export function changedValues(current: ChangeSet, saved: ChangeSet, keys: string[], grant: boolean) {
  const next = { ...current };
  for (const key of keys) {
    if (Boolean(saved[key]) === grant) delete next[key];
    else next[key] = grant;
  }
  return next;
}

export function savedActions(modules: ModulePermissionDto[]) {
  const saved: ChangeSet = {};
  for (const group of modules) {
    for (const action of group.actions ?? []) {
      saved[actionKey(group.moduleId, action.actionCode)] = action.permissionMask > 0;
    }
  }
  return saved;
}

/** The server refuses permissions that the person does not have. Those a role already gives may stay. */
export function grantableKeys(modules: ModulePermissionDto[], access: AdminAccess | null) {
  return new Set(modules.flatMap(module => (module.actions ?? [])
    .filter(action => action.permissionMask > 0 || hasPermission(access, module.moduleCode, action.actionBitValue))
    .map(action => actionKey(module.moduleId, action.actionCode))));
}

export function roleUpdates(modules: ModulePermissionDto[], changes: ChangeSet) {
  // The API replaces the entire action mask of each submitted module.
  return modules.flatMap(module => {
    const actions = module.actions ?? [];
    const key = (code: string) => actionKey(module.moduleId, code);
    if (!actions.some(action => key(action.actionCode) in changes)) return [];
    return [{
      moduleId: module.moduleId,
      actions: actions.map(action => ({
        actionCode: action.actionCode,
        isGranted: changes[key(action.actionCode)] ?? (action.permissionMask > 0),
      })),
    }];
  });
}

export function assignedRoles(ids: number[], changes: ChangeSet) {
  // Keep assignments that are outside the currently loaded role list.
  const next = new Set(ids);
  for (const [id, grant] of Object.entries(changes)) {
    if (grant) next.add(Number(id));
    else next.delete(Number(id));
  }
  return Array.from(next);
}

export function searchText(value: string) {
  return value.toLowerCase().normalize("NFD").replace(/\p{M}/gu, "").replaceAll("đ", "d").trim();
}
