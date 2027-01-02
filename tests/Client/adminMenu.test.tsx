import { describe, expect, test } from "bun:test";
import {
  getAdminCommandItems,
  getMenuItems,
  getRailMenuItems,
  resolveSelectedMenuKey,
  resolveSelectedRailKey,
} from "../../src/Client/app/admin/_layout/menuItems";
import { taxonomySections } from "../../src/Client/app/admin/_layout/taxonomy";
import { isSecurityPath, securitySections } from "../../src/Client/app/admin/_layout/security";
import { reportSections } from "../../src/Client/app/admin/_layout/reports";
import type { AdminAccess } from "../../src/Client/app/admin/_layout/permissions";

function collectKeys(items: ReturnType<typeof getMenuItems>): string[] {
  const keys: string[] = [];

  for (const item of items) {
    if (!item) continue;
    if (typeof item.key === "string") keys.push(item.key);
    if ("children" in item && Array.isArray(item.children)) {
      keys.push(...collectKeys(item.children));
    }
  }

  return keys;
}

describe("admin menu permission filtering", () => {
  test("a posts-only user does not see unrelated admin modules", () => {
    const access: AdminAccess = {
      grantAllPermissions: false,
      permissionMasks: { posts: 1 },
    };

    const keys = collectKeys(getMenuItems(access));

    expect(keys).toContain("/admin");
    expect(keys).toContain("/admin/posts");
    expect(keys).not.toContain("/admin/categories");
    expect(keys).not.toContain("/admin/users");
    expect(keys).not.toContain("/admin/roles");
    expect(keys).not.toContain("/admin/permissions");
    expect(keys).not.toContain("/admin/newsletter-subscriptions");
    expect(keys).not.toContain("/admin/telegram-subscriptions");
    expect(keys).not.toContain("/admin/short-links");
  });

  test("short links need their own permission and stay selected on a detail page", () => {
    const access = { grantAllPermissions: false, permissionMasks: { short_links: 1 } } as unknown as AdminAccess;

    expect(collectKeys(getMenuItems(access))).toContain("/admin/short-links");
    expect(collectKeys(getRailMenuItems(access))).toContain("/admin/short-links");
    expect(getAdminCommandItems(access).map((item) => item.href)).toContain("/admin/short-links");
    expect(resolveSelectedMenuKey("/admin/short-links/12")).toBe("/admin/short-links");
  });

  test("grant-all access sees all permission-controlled menu entries", () => {
    const access: AdminAccess = {
      grantAllPermissions: true,
      permissionMasks: {},
    };

    const keys = collectKeys(getMenuItems(access));

    expect(keys).toContain("/admin/posts");
    expect(keys).toContain("/admin/categories");
    expect(keys).not.toContain("/admin/tags");
    expect(keys).not.toContain("/admin/series");
    expect(taxonomySections(access, "vi").map(item => item.key)).toEqual(["categories", "tags", "series"]);
    expect(keys).toContain("/admin/users");
    expect(keys).not.toContain("/admin/roles");
    expect(keys).not.toContain("/admin/permissions");
    expect(securitySections(access, "vi").map(item => item.label)).toEqual(["Người dùng", "Vai trò", "Phân quyền", "Nhật ký thao tác"]);
    expect(keys).toContain("/admin/newsletter-subscriptions");
    expect(keys).not.toContain("/admin/telegram-subscriptions");
    expect(keys).toContain("/admin/settings/general");
  });

  test("security uses one menu entry, with direct links only for readable tabs", () => {
    for (const [users, roles, keys] of [
      [1, 1, ["users", "roles", "permissions"]],
      [2, 1, ["roles", "permissions"]],
      [1, 2, ["users"]],
      [0, 0, []],
    ] as const) {
      const access: AdminAccess = {
        grantAllPermissions: false,
        permissionMasks: { users, roles, posts: 1 },
        username: "editor",
        roles: [],
      };
      const paths = keys.map(key => "/admin/" + key);
      const rail = getRailMenuItems(access);
      for (const menu of [getMenuItems(access), rail]) {
        expect(collectKeys(menu).filter(isSecurityPath)).toEqual(paths.slice(0, 1));
        expect(collectKeys(menu)).not.toContain("access-group");
      }
      expect(securitySections(access, "en").map(item => item.href)).toEqual(paths);
      expect(getAdminCommandItems(access).map(item => item.href).filter(isSecurityPath)).toEqual(paths);
      for (const href of paths) {
        expect(resolveSelectedMenuKey(href + "/?tab=test", access)).toBe(paths[0]);
        expect(resolveSelectedRailKey(href + "#edit", rail)).toBe(paths[0]);
      }
    }
  });

  test("both menus point to the first readable taxonomy tab and stay active on deep links", () => {
    const access: AdminAccess = {
      grantAllPermissions: false,
      permissionMasks: { categories: 2, tags: 1, series: 5 },
      username: "editor",
      roles: [],
    };
    const rail = getRailMenuItems(access);
    for (const items of [rail, getMenuItems(access)]) {
      expect(collectKeys(items).filter(key => /^\/admin\/(categories|tags|series)$/.test(key))).toEqual(["/admin/tags"]);
    }
    expect(taxonomySections(access, "en").map(item => item.label)).toEqual(["Tags", "Series"]);
    expect(resolveSelectedMenuKey("/admin/series?from=test", access)).toBe("/admin/tags");
    expect(resolveSelectedRailKey("/admin/series", rail)).toBe("/admin/tags");
    expect(getAdminCommandItems(access).some(item => item.href === "/admin/series")).toBe(true);
    expect(taxonomySections(null, "vi")).toEqual([]);
  });

  test("each report is offered only to people who can read its data", () => {
    const all = ["posts", "comments", "members", "broadcasts", "short-links", "media", "system"].map(key => "/admin/reports/" + key);
    for (const [masks, hrefs] of [
      [{ posts: 1, comments: 2 }, ["/admin/reports/posts"]],
      [{ users: 1, settings: 1 }, ["/admin/reports/members", "/admin/reports/system"]],
      [{ posts: 1, comments: 1, users: 1, notifications: 1, short_links: 1, media: 1, settings: 1 }, all],
      [{ short_links: 1 }, ["/admin/reports/short-links"]],
      [{ short_links: 2 }, []],
      [{ tags: 1 }, []],
    ] as const) {
      const access: AdminAccess = { grantAllPermissions: false, permissionMasks: masks, username: "reader", roles: [] };
      const rail = getRailMenuItems(access);
      for (const menu of [getMenuItems(access), rail]) {
        const keys = collectKeys(menu);
        expect(keys.filter(key => key.startsWith("/admin/reports"))).toEqual([...hrefs]);
        expect(keys.includes("reports")).toBe(hrefs.length > 0);
      }
      expect(reportSections(access, "vi").map(item => item.href)).toEqual([...hrefs]);
      expect(getAdminCommandItems(access).map(item => item.href).filter(href => href.startsWith("/admin/reports"))).toEqual([...hrefs]);
      for (const href of hrefs) {
        expect(resolveSelectedMenuKey(href, access)).toBe(href);
        expect(resolveSelectedRailKey(href + "/", rail)).toBe(href);
      }
    }
  });

  test("audience and broadcasts have one selected entry and retain direct commands", () => {
    const access: AdminAccess = {
      grantAllPermissions: false,
      permissionMasks: { notifications: 1 },
      username: "reader",
      roles: [],
    };

    const keys = collectKeys(getMenuItems(access));

    expect(keys).toContain("/admin/newsletter-subscriptions");
    const rail = getRailMenuItems(access);
    for (const href of ["/admin/telegram-subscriptions", "/admin/broadcasts"]) {
      expect(keys).not.toContain(href);
      expect(collectKeys(rail)).not.toContain(href);
      expect(getAdminCommandItems(access).some(item => item.href === href)).toBe(true);
    }
    for (const href of ["/admin/telegram-subscriptions", "/admin/broadcasts/42/tracking", "/admin/newsletter-subscriptions/broadcast?channel=telegram"]) {
      expect(resolveSelectedMenuKey(href, access)).toBe("/admin/newsletter-subscriptions");
      expect(resolveSelectedRailKey(href, rail)).toBe("/admin/newsletter-subscriptions");
    }
    expect(getAdminCommandItems(access).some(item => item.key === "action-compose-broadcast")).toBe(false);
    expect(keys).not.toContain("/admin/posts");
  });

  test("rail menu compacts clusters to permitted top-level targets and command palette filters by permission", () => {
    const access: AdminAccess = {
      grantAllPermissions: false,
      permissionMasks: { tags: 1, roles: 1 },
      username: "taxonomist",
      roles: ["Role"],
    };
    const railKeys = collectKeys(getRailMenuItems(access, "vi"));
    expect(railKeys).toContain("/admin/tags");
    expect(railKeys).toContain("/admin/roles");
    expect(railKeys).not.toContain("/admin/posts");

    const commands = getAdminCommandItems(access, "en");
    expect(commands.some((c) => c.href === "/admin/tags")).toBe(true);
    expect(commands.some((c) => c.href === "/admin/posts/new")).toBe(false);
  });
});
