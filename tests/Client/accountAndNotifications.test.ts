import { describe, expect, test } from "bun:test";
import { ACTION_BITS, canAccessAdminPath, canManagePost, type AdminAccess } from "../../src/Client/app/admin/_layout/permissions";
import { accountErrorText } from "../../src/Client/libs/accountMessages";
import { auditActionLabel, auditDetails } from "../../src/Client/services/auditLogService";
import { cleanCode } from "../../src/Client/services/authService";
import { notificationText } from "../../src/Client/services/readerNotifications";

const access = (masks: Record<string, number>, userId = 5): AdminAccess =>
  ({ grantAllPermissions: false, permissionMasks: masks, username: "a", roles: [], userId });

describe("ownership of posts", () => {
  test("an author manages own posts, a publisher the posts of everybody", () => {
    const author = access({ posts: 1 | 2 | 4 });
    expect(canManagePost(author, { authorId: 5 }, ACTION_BITS.update)).toBe(true);
    expect(canManagePost(author, { authorId: 6 }, ACTION_BITS.update)).toBe(false);
    expect(canManagePost(author, { authorId: 5 }, ACTION_BITS.delete)).toBe(false);
    expect(canManagePost(access({ posts: 31 }), { authorId: 6 }, ACTION_BITS.delete)).toBe(true);
    expect(canManagePost({ ...author, userId: undefined }, {}, ACTION_BITS.update)).toBe(false);
  });

  test("the audit log and the trash have their own permissions", () => {
    expect(canAccessAdminPath("/admin/audit-logs", access({ posts: 31, users: 31 }))).toBe(false);
    expect(canAccessAdminPath("/admin/audit-logs", access({ audit_logs: 1 }))).toBe(true);
    expect(canAccessAdminPath("/admin/posts/trash", access({ posts: 1 }))).toBe(false);
    expect(canAccessAdminPath("/admin/posts/trash", access({ posts: 9 }))).toBe(true);
  });
});

describe("texts for people", () => {
  test("notifications name the person and the event", () => {
    expect(notificationText({ kind: "comment_reply", actorName: "Lan" }, "vi")).toBe("Lan đã trả lời bình luận của bạn");
    expect(notificationText({ kind: "followed_post", actorName: "Lan" }, "en")).toBe("Lan published a new post");
    expect(notificationText({ kind: "post_comment" }, "vi")).toBe("Một độc giả đã bình luận về bài viết của bạn");
  });

  test("account errors are in the language of the page", () => {
    const error = { body: { errors: ["The current password is wrong"] } };
    expect(accountErrorText(error, "vi", "x")).toBe("Mật khẩu hiện tại không đúng.");
    expect(accountErrorText(error, "en", "x")).toBe("The current password is wrong");
    expect(accountErrorText(null, "vi", "Dự phòng")).toBe("Dự phòng");
  });

  test("codes may be typed with spaces, and audit entries are readable", () => {
    expect(cleanCode(" 123 4-56 ")).toBe("123456");
    expect(auditActionLabel("UpdateUserRoles", "en")).toBe("Update user roles");
    expect(auditActionLabel("DeletePosts", "vi")).toBe("Xóa nhiều bài viết");
    expect(auditActionLabel("CreateCommentExport", "vi")).toBe("Xuất dữ liệu bình luận");
    expect(auditActionLabel("ExportPosts", "vi")).toBe("Xuất dữ liệu bài viết");
    expect(auditActionLabel("CreateBroadcast", "vi")).toBe("Tạo chiến dịch");
    expect(auditActionLabel("SomethingNew", "vi")).toBe("Something new");
    expect(auditDetails('{"id":1}')).toBe('{\n  "id": 1\n}');
    expect(auditDetails("not json")).toBe("not json");
  });
});
