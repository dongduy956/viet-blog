import { describe, expect, test } from "bun:test";
import {
  buildAdminBreadcrumbs,
  filterWorkspaceTabs,
  handleWorkspaceTabClick,
  toggleSelectionKey,
} from "../../src/Client/components/admin/ui/workspace";
import { ACTION_BITS, type AdminAccess } from "../../src/Client/app/admin/_layout/permissions";

describe("admin workspace UI helpers", () => {
  test("filterWorkspaceTabs hides tabs without read permission", () => {
    const access: AdminAccess = {
      grantAllPermissions: false,
      permissionMasks: { categories: ACTION_BITS.read, series: ACTION_BITS.read },
      username: "editor",
      roles: ["Editor"],
    };
    const tabs = [
      { key: "categories", href: "/admin/categories", label: "Categories", module: "categories", actionBit: ACTION_BITS.read },
      { key: "tags", href: "/admin/tags", label: "Tags", module: "tags", actionBit: ACTION_BITS.read },
      { key: "series", href: "/admin/series", label: "Series", module: "series", actionBit: ACTION_BITS.read },
    ];
    expect(filterWorkspaceTabs(tabs, access).map((t) => t.key)).toEqual(["categories", "series"]);
  });

  test("taxonomy deep links show the shared menu and the current tab", () => {
    expect(buildAdminBreadcrumbs("/admin/tags?tab=tags", "vi")).toEqual([
      { label: "Admin", href: "/admin" },
      { label: "Phân loại" },
      { label: "Thẻ từ khóa" },
    ]);
    expect(buildAdminBreadcrumbs("/admin/series", "en").map(item => item.label))
      .toEqual(["Admin", "Taxonomy", "Series"]);
  });

  test("security breadcrumbs show the common section without linking to a restricted tab", () => {
    expect(buildAdminBreadcrumbs("/admin/permissions?role=1", "vi")).toEqual([
      { label: "Admin", href: "/admin" },
      { label: "Bảo mật & phân quyền" },
      { label: "Phân quyền" },
    ]);
    expect(buildAdminBreadcrumbs("/admin/roles", "en").map(item => item.label))
      .toEqual(["Admin", "Security & access", "Roles"]);
  });

  test("post breadcrumbs distinguish read-only details from editing", () => {
    expect(buildAdminBreadcrumbs("/admin/posts/42", "vi", false).at(-1)?.label).toBe("Chi tiết #42");
    expect(buildAdminBreadcrumbs("/admin/posts/42", "en", false).at(-1)?.label).toBe("Details #42");
    expect(buildAdminBreadcrumbs("/admin/posts/new", "vi", false).at(-1)?.label).toBe("Viết bài mới");
  });

  test("report breadcrumbs use the report names, not the names of the managed pages", () => {
    expect(buildAdminBreadcrumbs("/admin/reports/media", "vi")).toEqual([
      { label: "Admin", href: "/admin" }, { label: "Báo cáo" }, { label: "Thư viện tệp" },
    ]);
    expect(buildAdminBreadcrumbs("/admin/reports/members", "en").map(item => item.label)).toEqual(["Admin", "Reports", "Members"]);
  });

  test("buildAdminBreadcrumbs produces accurate hierarchy for nested post editor and broadcast tracking", () => {
    expect(buildAdminBreadcrumbs("/admin/posts/new", "vi").map((b) => b.label)).toEqual([
      "Admin",
      "Bài viết",
      "Viết bài mới",
    ]);
    expect(buildAdminBreadcrumbs("/admin/posts/42", "en").map((b) => b.label)).toEqual([
      "Admin",
      "Posts",
      "Edit #42",
    ]);
    expect(buildAdminBreadcrumbs("/admin/broadcasts/9/tracking", "en").map((b) => b.label)).toEqual([
      "Admin",
      "Audience & broadcasts",
      "Broadcast History",
      "#9",
      "Performance",
    ]);
  });

  test("toggleSelectionKey adds and removes keys idempotently for mobile/desktop parity", () => {
    expect(toggleSelectionKey([1, 2], 3, true)).toEqual([1, 2, 3]);
    expect(toggleSelectionKey([1, 2], 2, true)).toEqual([1, 2]);
    expect(toggleSelectionKey([1, 2, 3], 2, false)).toEqual([1, 3]);
  });

  test("handleWorkspaceTabClick prevents navigation only when onBeforeNavigate returns false", () => {
    const tab = { key: "users", href: "/admin/users", label: "Users" };

    let prevented = false;
    expect(
      handleWorkspaceTabClick(tab, { preventDefault: () => { prevented = true; } }, () => false),
    ).toBe(false);
    expect(prevented).toBe(true);

    let allowedPrevented = false;
    expect(
      handleWorkspaceTabClick(tab, { preventDefault: () => { allowedPrevented = true; } }, () => true),
    ).toBe(true);
    expect(allowedPrevented).toBe(false);

    let defaultPrevented = false;
    expect(
      handleWorkspaceTabClick(tab, { preventDefault: () => { defaultPrevented = true; } }),
    ).toBe(true);
    expect(defaultPrevented).toBe(false);
  });
});
