import { describe, expect, test } from "bun:test";
import { resolveAdminGuard } from "../../src/Client/app/admin/_layout/hooks";

function createToken(payload: Record<string, unknown>) {
  const encode = (value: Record<string, unknown>) =>
    btoa(JSON.stringify(value))
      .replace(/=/g, "")
      .replace(/\+/g, "-")
      .replace(/\//g, "_");

  return `${encode({ alg: "none", typ: "JWT" })}.${encode(payload)}.`;
}

const postsReader = createToken({
  perm: ["posts:1"],
  exp: Math.floor(Date.now() / 1000) + 60,
});

describe("admin auth guard", () => {
  test("sends guests to login except on standalone pages", () => {
    expect(resolveAdminGuard("/admin/posts", null)).toEqual({
      access: null,
      outcome: "login",
      hasInvalidToken: false,
    });
    expect(resolveAdminGuard("/admin/login", null).outcome).toBe("allow");
    expect(resolveAdminGuard("/admin/403", null).outcome).toBe("allow");
  });

  test("flags an unreadable token so it can be cleared", () => {
    expect(resolveAdminGuard("/admin/posts", "broken")).toEqual({
      access: null,
      outcome: "login",
      hasInvalidToken: true,
    });
    expect(resolveAdminGuard("/admin/login", "broken")).toEqual({
      access: null,
      outcome: "allow",
      hasInvalidToken: true,
    });
  });

  test("moves signed-in users off the login page", () => {
    const decision = resolveAdminGuard("/admin/login", postsReader);

    expect(decision.outcome).toBe("leaveLogin");
    expect(decision.access).not.toBeNull();
  });

  test("applies page permissions to signed-in users", () => {
    expect(resolveAdminGuard("/admin/posts", postsReader).outcome).toBe("allow");
    expect(resolveAdminGuard("/admin/users", postsReader).outcome).toBe("forbidden");
    expect(resolveAdminGuard("/admin/403", postsReader).outcome).toBe("allow");
  });
});
