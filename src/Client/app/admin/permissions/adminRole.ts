import type { AdminAccess } from "../_layout/permissions";

type RoleLike = {
  id?: number;
  code?: string;
};

type UserLike = {
  roles?: Array<{ id: number }> | null;
};

export function isAdminRole(_role?: RoleLike | null) {
  return _role?.code?.trim().toUpperCase() === "ADMIN";
}

export function userHasAdminRole(_user: UserLike | null | undefined, _roles: RoleLike[]) {
  if (!_user?.roles?.length) return false;

  const adminRoleIds = new Set(
    _roles
      .filter(isAdminRole)
      .map((role) => role.id)
      .filter((id): id is number => typeof id === "number"),
  );

  return _user.roles.some((role) => adminRoleIds.has(role.id));
}

/** The server lets only a person with full access change an account that has it. */
export function canChangeAccount(
  access: AdminAccess | null,
  user: UserLike | null | undefined,
  roles: RoleLike[],
) {
  return Boolean(access?.grantAllPermissions) || !userHasAdminRole(user, roles);
}
