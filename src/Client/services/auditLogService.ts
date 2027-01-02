import { usePrivateApi } from "@/libs/api";
import type { Locale } from "@/locales/dictionary";

export interface AuditLog {
    id: number;
    actorId?: number;
    actorName?: string;
    actorUsername?: string;
    action: string;
    module: string;
    entityId?: number;
    details?: string;
    ipAddress?: string;
    userAgent?: string;
    createdAt: string;
}

export interface AuditLogCatalog {
    logs?: AuditLog[];
    hasMore?: boolean;
}

export interface AuditLogQuery {
    actorId?: number;
    module?: string;
    entityId?: number;
    from?: string;
    to?: string;
    beforeId?: number;
    limit?: number;
}

export function useAuditLogs(query: AuditLogQuery) {
    const params = new URLSearchParams();
    for (const [key, value] of Object.entries(query)) if (value) params.set(key, String(value));
    return usePrivateApi<AuditLogCatalog>(`/api/admin/audit-logs?${params}`);
}

const VERBS: Record<string, string> = {
    Create: "Tạo", Update: "Sửa", Delete: "Xóa", Restore: "Khôi phục", Deactivate: "Ngừng", Cancel: "Hủy", Export: "Xuất",
};
const OBJECTS: Record<string, string> = {
    Post: "bài viết", Posts: "nhiều bài viết", Comment: "bình luận", Comments: "nhiều bình luận",
    Category: "chuyên mục", Categories: "nhiều chuyên mục", Series: "chuỗi bài", SeriesBatch: "nhiều chuỗi bài",
    Tag: "thẻ", Tags: "nhiều thẻ", User: "người dùng", Users: "nhiều người dùng", Role: "vai trò", Roles: "nhiều vai trò",
    ShortLink: "link rút gọn", ShortLinks: "nhiều link rút gọn",
    Settings: "cài đặt", File: "tệp media", Broadcast: "chiến dịch", Broadcasts: "nhiều chiến dịch",
    NewsletterSubscription: "đăng ký bản tin", NewsletterSubscriptions: "nhiều đăng ký bản tin",
    TelegramSubscription: "đăng ký Telegram", TelegramSubscriptions: "nhiều đăng ký Telegram",
};
const WHOLE: Record<string, string> = {
    UpsertRoles: "Gán vai trò cho người dùng", UpsertRolePermissions: "Sửa quyền của vai trò",
    UpdateCommentStatus: "Duyệt bình luận", UpdateCommentStatuses: "Duyệt nhiều bình luận",
    ChangePassword: "Đổi mật khẩu", DeleteAccount: "Tự xóa tài khoản",
    EnableTwoFactor: "Bật xác thực hai bước", DisableTwoFactor: "Tắt xác thực hai bước",
};

/** "UpdatePost" becomes "Update post" or "Sửa bài viết". A name that is not known here is shown in English. */
export function auditActionLabel(action: string, locale: Locale) {
    if (locale === "vi") {
        if (WHOLE[action]) return WHOLE[action];
        const exported = /^(?:Export|Create)(.+?)(?:Export)?$/.exec(action);
        if (exported && /Export/.test(action)) {
            const plain = OBJECTS[exported[1]]?.replace(/^nhiều /, "");
            if (plain) return `Xuất dữ liệu ${plain}`;
        }
        const [, verb = "", object = ""] = /^([A-Z][a-z]+)(.+)$/.exec(action) ?? [];
        if (VERBS[verb] && OBJECTS[object]) return `${VERBS[verb]} ${OBJECTS[object]}`;
    }
    const words = action.replace(/([a-z0-9])([A-Z])/g, "$1 $2").toLowerCase();
    return words.charAt(0).toUpperCase() + words.slice(1);
}

export function auditDetails(details?: string) {
    if (!details) return "";
    try {
        return JSON.stringify(JSON.parse(details), null, 2);
    } catch {
        return details;
    }
}
