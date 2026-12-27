const numericFields = new Set([
    "actionBitValue", "actorId", "authorCount", "authorId", "authorIds",
    "categoryId", "categoryIds", "completedCount", "coverMediaId",
    "deletedCount", "expiresIn", "fileSize", "followerCount", "followingCount",
    "grantingRoleIds", "height", "id", "ids", "maxReadingTime", "minReadingTime",
    "moduleId", "newSavedCount", "page", "pageSize", "parentId", "permissionMask",
    "postCount", "postId", "postIds", "previousReadCount", "previousReadingMinutes",
    "readCount", "readingMinutes", "readingTimeMinutes", "requiredActionBit",
    "roleId", "roleIds", "rowsWritten", "saveCount", "savedCount", "seriesId",
    "seriesIds", "sortOrder", "tagId", "tagIds", "telegramUserId", "topicCount",
    "totalAuthors", "totalCount", "totalPosts", "totalViews", "updatedBy",
    "uploaderId", "userId", "userIds", "viewCount", "width",
]);

export function normalizeApiData<Value>(value: Value, fieldName = ""): Value {
    if (typeof value === "string" && numericFields.has(fieldName) && /^-?\d+$/.test(value)) {
        const number = Number(value);
        if (Number.isSafeInteger(number)) return number as Value;
    }
    if (Array.isArray(value)) {
        return value.map(item => normalizeApiData(item, fieldName)) as Value;
    }
    if (value !== null && typeof value === "object") {
        return Object.fromEntries(Object.entries(value).map(([key, item]) =>
            [key, normalizeApiData(item, key)])) as Value;
    }
    return value;
}
