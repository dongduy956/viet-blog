import { describe, expect, test } from "bun:test";
import {
  canAccessAdminPath,
  canAssignUserRoles,
  hasPermission,
  parseAdminAccessToken,
} from "../../src/Client/app/admin/_layout/permissions";

function createToken(payload: Record<string, unknown>) {
  const encode = (value: Record<string, unknown>) =>
    btoa(JSON.stringify(value))
      .replace(/=/g, "")
      .replace(/\+/g, "-")
      .replace(/\//g, "_");

  return `${encode({ alg: "none", typ: "JWT" })}.${encode(payload)}.`;
}

describe("admin permissions", () => {
  test("parses permission claims and enforces module/action bits", () => {
    const token = createToken({
      perm: ["posts:3", "users:1"],
      exp: Math.floor(Date.now() / 1000) + 60,
    });

    const access = parseAdminAccessToken(token);

    expect(hasPermission(access, "posts", 1)).toBe(true);
    expect(hasPermission(access, "posts", 2)).toBe(true);
    expect(hasPermission(access, "posts", 4)).toBe(false);
    expect(hasPermission(access, "users", 1)).toBe(true);
  });

  test("grant-all tokens can access every admin module", () => {
    const token = createToken({
      grant_all_permissions: "true",
      exp: Math.floor(Date.now() / 1000) + 60,
    });

    const access = parseAdminAccessToken(token);

    expect(hasPermission(access, "roles", 8)).toBe(true);
    expect(canAccessAdminPath("/admin/users", access)).toBe(true);
    expect(canAccessAdminPath("/admin/permissions", access)).toBe(true);
  });

  test("direct admin URLs require read permission for their module", () => {
    const token = createToken({
      perm: "posts:1",
      exp: Math.floor(Date.now() / 1000) + 60,
    });
    const access = parseAdminAccessToken(token);

    expect(canAccessAdminPath("/admin", access)).toBe(true);
    expect(canAccessAdminPath("/admin/posts", access)).toBe(true);
    expect(canAccessAdminPath("/admin/users", access)).toBe(false);
    expect(canAccessAdminPath("/admin/roles", access)).toBe(false);
    expect(canAccessAdminPath("/admin/newsletter-subscriptions", access)).toBe(false);
    expect(canAccessAdminPath("/admin/telegram-subscriptions", access)).toBe(false);
  });

  test("newsletter subscriptions require notifications read permission", () => {
    const token = createToken({
      perm: "notifications:1",
      exp: Math.floor(Date.now() / 1000) + 60,
    });
    const access = parseAdminAccessToken(token);

    expect(canAccessAdminPath("/admin/newsletter-subscriptions", access)).toBe(true);
    expect(canAccessAdminPath("/admin/telegram-subscriptions", access)).toBe(true);
    expect(canAccessAdminPath("/admin/broadcasts", access)).toBe(true);
    expect(canAccessAdminPath("/admin/broadcasts/42", access)).toBe(true);
    expect(canAccessAdminPath("/admin/broadcasts/42/tracking", access)).toBe(true);
    expect(canAccessAdminPath("/admin/broadcasts/42/tracking", null)).toBe(false);
    expect(canAccessAdminPath("/admin/broadcasts/42/tracking", {
      ...access!, permissionMasks: { posts: 1, notifications: 4 },
    })).toBe(false);
    expect(canAccessAdminPath("/admin/newsletter-subscriptions/broadcast", access)).toBe(false);
    expect(canAccessAdminPath("/admin/posts", access)).toBe(false);
  });

  test("newsletter broadcast requires notifications update permission", () => {
    const token = createToken({
      perm: ["posts:1", "notifications:4"],
      exp: Math.floor(Date.now() / 1000) + 60,
    });
    const access = parseAdminAccessToken(token);

    expect(canAccessAdminPath("/admin/newsletter-subscriptions", access)).toBe(false);
    expect(canAccessAdminPath("/admin/telegram-subscriptions", access)).toBe(false);
    expect(canAccessAdminPath("/admin/broadcasts", access)).toBe(false);
    expect(canAccessAdminPath("/admin/newsletter-subscriptions/broadcast", access)).toBe(true);
  });

  test("assigning roles requires the rights the server asks for", () => {
    const access = (...perm: string[]) =>
      parseAdminAccessToken(createToken({ perm, exp: Math.floor(Date.now() / 1000) + 60 }));

    expect(canAssignUserRoles(access("users:5", "roles:5"))).toBe(true);
    expect(canAssignUserRoles(access("users:3", "roles:5"))).toBe(false);
    expect(canAssignUserRoles(access("users:5", "roles:1"))).toBe(false);
    expect(canAssignUserRoles(access("users:5", "roles:4"))).toBe(false);
    expect(canAssignUserRoles(null)).toBe(false);
  });

  test("malformed tokens are rejected", () => {
    expect(parseAdminAccessToken("not-a-jwt")).toBeNull();
  });

  test("creating a new post page requires posts create permission while viewing post details requires read", () => {
    const readOnlyAccess = parseAdminAccessToken(createToken({ perm: "posts:1", exp: Math.floor(Date.now() / 1000) + 60 }));
    const creatorAccess = parseAdminAccessToken(createToken({ perm: "posts:3", exp: Math.floor(Date.now() / 1000) + 60 }));

    expect(canAccessAdminPath("/admin/posts/42", readOnlyAccess)).toBe(true);
    expect(canAccessAdminPath("/admin/posts/new", readOnlyAccess)).toBe(false);
    expect(canAccessAdminPath("/admin/posts/new", creatorAccess)).toBe(true);
  });
});
