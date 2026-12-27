import { describe, expect, test } from "bun:test";
import {
  isAdminRole,
  userHasAdminRole,
} from "../../src/Client/app/admin/permissions/adminRole";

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
});
