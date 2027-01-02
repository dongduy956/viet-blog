import { readJwtPayload, tokenUserId, type JwtPayload } from "@/libs/jwt";

export const ACTION_BITS = {
  read: 1,
  create: 2,
  update: 4,
  delete: 8,
  publish: 16,
} as const;

export interface AdminAccess {
  grantAllPermissions: boolean;
  permissionMasks: Record<string, number>;
  username: string;
  roles: string[];
  userId?: number;
}

const ADMIN_ROUTE_PERMISSIONS = [
  {
    path: "/admin/broadcasts",
    module: "notifications",
    actionBit: ACTION_BITS.read,
  },
  {
    path: "/admin/newsletter-subscriptions/broadcast",
    module: "notifications",
    actionBit: ACTION_BITS.update,
  },
  {
    path: "/admin/telegram-subscriptions",
    module: "notifications",
    actionBit: ACTION_BITS.read,
  },
  { path: "/admin/posts/new", module: "posts", actionBit: ACTION_BITS.create },
  { path: "/admin/posts/trash", module: "posts", actionBit: ACTION_BITS.delete },
  { path: "/admin/posts", module: "posts", actionBit: ACTION_BITS.read },
  { path: "/admin/comments", module: "comments", actionBit: ACTION_BITS.read },
  { path: "/admin/categories", module: "categories", actionBit: ACTION_BITS.read },
  { path: "/admin/tags", module: "tags", actionBit: ACTION_BITS.read },
  { path: "/admin/series", module: "series", actionBit: ACTION_BITS.read },
  { path: "/admin/media", module: "media", actionBit: ACTION_BITS.read },
  { path: "/admin/short-links", module: "short_links", actionBit: ACTION_BITS.read },
  { path: "/admin/users", module: "users", actionBit: ACTION_BITS.read },
  { path: "/admin/roles", module: "roles", actionBit: ACTION_BITS.read },
  { path: "/admin/permissions", module: "roles", actionBit: ACTION_BITS.read },
  { path: "/admin/audit-logs", module: "audit_logs", actionBit: ACTION_BITS.read },
  {
    path: "/admin/newsletter-subscriptions",
    module: "notifications",
    actionBit: ACTION_BITS.read,
  },
  { path: "/admin/settings/general", module: "settings", actionBit: ACTION_BITS.read },
  { path: "/admin/reports/posts", module: "posts", actionBit: ACTION_BITS.read },
  { path: "/admin/reports/comments", module: "comments", actionBit: ACTION_BITS.read },
  { path: "/admin/reports/members", module: "users", actionBit: ACTION_BITS.read },
  { path: "/admin/reports/broadcasts", module: "notifications", actionBit: ACTION_BITS.read },
  { path: "/admin/reports/short-links", module: "short_links", actionBit: ACTION_BITS.read },
  { path: "/admin/reports/media", module: "media", actionBit: ACTION_BITS.read },
  { path: "/admin/reports/system", module: "settings", actionBit: ACTION_BITS.read },
] as const;

function permissionClaims(payload: JwtPayload): string[] {
  const claim = payload.perm;
  if (typeof claim === "string") return [claim];
  if (Array.isArray(claim)) {
    return claim.filter((value): value is string => typeof value === "string");
  }
  return [];
}

export function parseAdminAccessToken(token: string): AdminAccess | null {
  const payload = readJwtPayload(token);
  if (!payload) return null;

  const permissionMasks: Record<string, number> = {};
  for (const permission of permissionClaims(payload)) {
    const separatorIndex = permission.indexOf(":");
    if (separatorIndex <= 0) continue;

    const moduleKey = permission.slice(0, separatorIndex).trim().toLowerCase();
    const mask = Number(permission.slice(separatorIndex + 1));
    if (!moduleKey || !Number.isSafeInteger(mask) || mask < 0) continue;

    permissionMasks[moduleKey] = (permissionMasks[moduleKey] ?? 0) | mask;
  }

  return {
    grantAllPermissions:
      payload.grant_all_permissions === true || payload.grant_all_permissions === "true",
    permissionMasks,
    username: String(payload.unique_name ?? payload.name ?? payload["http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name"] ?? ""),
    roles: [payload.role ?? payload["http://schemas.microsoft.com/ws/2008/06/identity/claims/role"] ?? []].flat().filter((value): value is string => typeof value === "string"),
    userId: Number(tokenUserId(token)) || undefined,
  };
}

export function hasPermission(
  access: AdminAccess | null,
  moduleKey: string,
  actionBit: number,
) {
  if (!access) return false;
  if (access.grantAllPermissions) return true;

  const mask = access.permissionMasks[moduleKey.toLowerCase()] ?? 0;
  return (mask & actionBit) === actionBit;
}

/** Authors work on their own posts. The publish right covers the posts of everybody. */
export function canManagePost(access: AdminAccess | null, post: { authorId?: number }, actionBit: number) {
  return hasPermission(access, "posts", actionBit) &&
    (hasPermission(access, "posts", ACTION_BITS.publish) || (!!access?.userId && access.userId === post.authorId));
}

/** Giving a role changes the account as well, so the server asks for both update rights. */
export function canAssignUserRoles(access: AdminAccess | null) {
  return hasPermission(access, "users", ACTION_BITS.update) &&
    hasPermission(access, "roles", ACTION_BITS.read | ACTION_BITS.update);
}

export function canAccessAdminPath(pathname: string, access: AdminAccess | null) {
  if (!access) return false;

  if (!access.grantAllPermissions && !Object.values(access.permissionMasks).some(mask => (mask & ACTION_BITS.read) !== 0)) return false;

  const requirement = ADMIN_ROUTE_PERMISSIONS.find(
    (route) => pathname === route.path || pathname.startsWith(`${route.path}/`),
  );

  return requirement
    ? hasPermission(access, requirement.module, requirement.actionBit)
    : true;
}
