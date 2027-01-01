import { describe, expect, test } from "bun:test";
import {
  actionKey, assignedRoles, changedValues, grantableKeys, roleUpdates, savedActions, searchText,
} from "../../src/Client/app/admin/permissions/permissionDraft";

const modules = ["posts", "tags"].map((moduleCode, i) => ({
  moduleId: i + 1,
  moduleName: moduleCode,
  moduleDescription: null,
  moduleCode,
  grantingRoleIds: [],
  actions: ["READ", "CREATE", "UPDATE"].map((actionCode, index) => ({
    actionCode,
    actionName: actionCode,
    actionBitValue: 2 ** index,
    actionDescription: null,
    permissionMask: index === 1 ? 0 : 2 ** index,
  })),
}));

describe("permission drafts", () => {
  test("undoing a single cell removes its pending change", () => {
    const saved = savedActions(modules);
    const keys = [actionKey(1, "CREATE")];
    const draft = changedValues({}, saved, keys, true);
    expect(changedValues(draft, saved, keys, false)).toEqual({});
    expect(saved[keys[0]]).toBe(false);
  });

  test("only permissions that the person has, or that the role already gives, can be ticked", () => {
    const access = (permissionMasks: Record<string, number>, grantAllPermissions = false) =>
      ({ permissionMasks, grantAllPermissions, username: "", roles: [] });
    // Both roles already have READ and UPDATE.
    const [create, tagCreate] = [actionKey(1, "CREATE"), actionKey(2, "CREATE")];

    const none = grantableKeys(modules, access({ roles: 4 }));
    expect([create, tagCreate, actionKey(1, "READ")].map(key => none.has(key))).toEqual([false, false, true]);
    const some = grantableKeys(modules, access({ posts: 2 }));
    expect([create, tagCreate].map(key => some.has(key))).toEqual([true, false]);
    expect(grantableKeys(modules, access({}, true)).size).toBe(6);
  });

  test("filtered updates keep other action bits and skip untouched modules", () => {
    const saved = savedActions(modules);
    const draft = changedValues({}, saved, [actionKey(2, "READ")], false);
    expect(roleUpdates(modules, draft)).toEqual([{
      moduleId: 2,
      actions: [
        { actionCode: "READ", isGranted: false },
        { actionCode: "CREATE", isGranted: false },
        { actionCode: "UPDATE", isGranted: true },
      ],
    }]);
  });

  test("bulk changes only mark permissions whose state changed", () => {
    const saved = savedActions(modules);
    const keys = Object.keys(saved);
    expect(changedValues({}, saved, keys, true)).toEqual({ "1/CREATE": true, "2/CREATE": true });
    expect(roleUpdates(modules, {})).toEqual([]);
  });

  test("editing user roles keeps assignments outside the loaded page", () => {
    expect(assignedRoles([1, 2, 501], { 1: false, 3: true })).toEqual([2, 501, 3]);
  });

  test("search matches Vietnamese text without diacritics", () => {
    expect(searchText("  NGƯỜI DÙNG ĐẶC BIỆT ")).toBe("nguoi dung dac biet");
  });
});
