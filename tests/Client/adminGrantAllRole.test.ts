import { describe, expect, test } from "bun:test";
import {
  canChangeAccount,
  isAdminRole,
  userHasAdminRole,
} from "../../src/Client/app/admin/permissions/adminRole";
import type { AdminAccess } from "../../src/Client/app/admin/_layout/permissions";

describe("admin grant-all permission rules", () => {
  test("recognizes the ADMIN role regardless of code casing or surrounding whitespace", () => {
    expect(isAdminRole({ code: "ADMIN" })).toBe(true);
    expect(isAdminRole({ code: " admin " })).toBe(true);
    expect(isAdminRole({ code: "EDITOR" })).toBe(false);
  });

  test("recognizes a user assigned to the ADMIN role by role id", () => {
    const roles = [
      { id: 1, code: "EDITOR" },
      { id: 2, code: "ADMIN" },
    ];

    expect(userHasAdminRole({ roles: [{ id: 2 }] }, roles)).toBe(true);
    expect(userHasAdminRole({ roles: [{ id: 1 }] }, roles)).toBe(false);
    expect(userHasAdminRole({ roles: [] }, roles)).toBe(false);
  });

  test("treats a role without a code as an ordinary role", () => {
    expect(isAdminRole({ id: 1 })).toBe(false);
    expect(userHasAdminRole({ roles: [{ id: 2 }] }, [{ id: 1 }, { id: 2, code: "ADMIN" }])).toBe(true);
  });

  test("lets only a person with full access change an administrator account", () => {
    const roles = [
      { id: 1, code: "EDITOR" },
      { id: 2, code: "ADMIN" },
    ];
    const editor = { roles: [{ id: 1 }] };
    const administrator = { roles: [{ id: 1 }, { id: 2 }] };
    const access = (grantAllPermissions: boolean): AdminAccess => ({
      grantAllPermissions, permissionMasks: { users: 31, roles: 31 }, username: "", roles: [],
    });

    expect(canChangeAccount(access(true), administrator, roles)).toBe(true);
    expect(canChangeAccount(access(false), administrator, roles)).toBe(false);
    expect(canChangeAccount(access(false), editor, roles)).toBe(true);
    expect(canChangeAccount(null, administrator, roles)).toBe(false);
  });
});
