// ---------------------------------------------------------------------------
// Domain DTOs – mapped from backend proto & C# records
// ---------------------------------------------------------------------------

// ================================= Auth =================================

export interface LoginCredential {
    username: string;
    password?: string;
    mode?: "password" | "otp" | "two_factor";
    code?: string;
    twoFactorTicket?: string;
}

export interface LoginOtpTarget {
    email: string;
}
export interface LoginOtpChallenge {
    accepted: boolean;
}

export interface AuthToken {
    accessToken: string;
    refreshToken: string;
    expiresIn: number;
    /** Set instead of the tokens when the account also needs a code. */
    twoFactorTicket?: string;
}

export interface TwoFactorStatus {
    enabled?: boolean;
    recoveryCodesLeft?: number;
}

export interface TwoFactorSetup {
    secret: string;
    uri: string;
}

export interface AccountIdentity {
    email: string;
}

export interface ForgotChallenge {
    accepted: boolean;
}

export interface PasswordReset {
    email: string;
    token: string;
    code: string;
    newPassword: string;
}

export interface PasswordResetChallenge {
    success: boolean;
}

export interface Registration {
    email: string;
    username: string;
    displayName: string;
    password: string;
    avatarFileContent?: string;
    avatarFileName?: string;
    avatarMimeType?: string;
}

export interface RegisteredUser {
    userId: number;
    email: string;
    username: string;
    avatarUploaded: boolean;
}

export interface TokenRefresh {
    refreshToken: string;
}

export interface LogoutResult {
    success: boolean;
}

export interface TokenValidation {
    isValid: boolean;
    userId?: number;
    username?: string;
    permissions?: string[];
}

// ================================= User =================================

export interface UserRoleDto {
    id: number;
    name: string;
}

export interface UserDto {
    id: number;
    email: string;
    username: string;
    displayName: string;
    avatarUrl: string | null;
    bio: string | null;
    isActive: boolean;
    createdAt: string;
    roles: UserRoleDto[] | null;
}

export interface UserProfileMessage {
    id: number;
    email: string;
    username: string;
    displayName: string;
    avatarUrl: string | null;
    bio: string | null;
    isActive: boolean;
    createdAt: string;
    roles: UserRoleDto[];
}

export interface PublicUserProfileMessage {
    id: number;
    username: string;
    displayName: string;
    avatarUrl: string | null;
    bio: string | null;
    createdAt: string;
    followerCount: number;
    followingCount: number;
}

export interface ListPublicUsersResponse {
    users: PublicUserProfileMessage[];
    totalCount: number;
    before?: string | null;
    after?: string | null;
}

export interface CurrentUserProfile {
    id: number;
    email: string;
    username: string;
    displayName: string;
    avatarUrl: string | null;
    bio: string | null;
    isActive: boolean;
    isEmailConfirmed?: boolean;
    createdAt: string;
    roles?: Array<{ id: number; name: string }>;
}

export interface UpdateCurrentUserRequest {
    email?: string;
    username?: string;
    displayName?: string;
    bio?: string;
    avatarFileContent?: string;
    avatarFileName?: string;
    avatarMimeType?: string;
}

export interface UserCreation {
    email: string;
    username: string;
    displayName: string;
    password: string;
    bio?: string;
    avatarFileContent?: string;
    avatarFileName?: string;
    avatarMimeType?: string;
}
export type CreateUserRequest = UserCreation;

export interface UserDetail {
    id: number;
    email: string;
    username: string;
    displayName: string;
    avatarUrl: string | null;
    bio: string | null;
    isActive?: boolean;
}
export type CreateUserResponse = UserDetail;

export interface UserUpdate {
    id: number;
    email?: string;
    username?: string;
    displayName?: string;
    bio?: string;
    isActive?: boolean;
    avatarFileContent?: string;
    avatarFileName?: string;
    avatarMimeType?: string;
}
export type UpdateUserRequest = UserUpdate;
export type UpdateUserResponse = UserDetail;

export interface BatchDeletionResult {
    deletedCount: number;
}
export type DeleteManyResponse = BatchDeletionResult;

export interface UserParams {
    before?: string;
    after?: string;
    limit?: number;
    search?: string;
    isActive?: boolean;
    roleIds?: number[];
    createdAtFrom?: string;
    createdAtTo?: string;
}
export type ListUsersRequest = UserParams;

export interface UserCatalog {
    users: UserProfileMessage[];
    before: string | null;
    after: string | null;
}
export type ListUsersResponse = UserCatalog;

export type UpsertUserRolesResponse = UserDetail;

// ================================= Role =================================

export interface RoleProfileMessage {
    id: number;
    code: string;
    name: string;
    description: string;
    isSystem: boolean;
    isActive: boolean;
    createdAt: string;
}

export interface RoleCreation {
    code: string;
    name: string;
    description: string;
}
export type CreateRoleRequest = RoleCreation;

export interface RoleDetail {
    role: RoleProfileMessage;
}
export type CreateRoleResponse = RoleDetail;

export interface RoleUpdate {
    id: number;
    code?: string;
    name?: string;
    description?: string;
    isActive?: boolean;
}
export type UpdateRoleRequest = RoleUpdate;
export type UpdateRoleResponse = RoleDetail;

export interface RoleParams {
    before?: string;
    after?: string;
    limit?: number;
    search?: string;
    isSystem?: boolean;
    isActive?: boolean;
    createdAtFrom?: string;
    createdAtTo?: string;
}
export type ListRolesRequest = RoleParams;

export interface RoleCatalog {
    roles: RoleProfileMessage[];
    before: string | null;
    after: string | null;
}
export type ListRolesResponse = RoleCatalog;

export interface DeleteRoleResult {
    success: boolean;
}

// ============================ Permission ===============================

export interface ActionPermissionDto {
    actionCode: string;
    actionName: string;
    actionDescription: string | null;
    actionBitValue: number;
    permissionMask: number;
}

export interface ModulePermissionDto {
    moduleId: number;
    moduleCode: string;
    moduleName: string;
    moduleDescription: string | null;
    actions: ActionPermissionDto[];
    grantingRoleIds: number[];
}

export interface ModulePermissions {
    modules: ModulePermissionDto[];
}

export interface ActionPermissionInput {
    actionCode: string;
    isGranted: boolean;
}

export interface ModulePermissionInput {
    moduleId: number;
    actions: ActionPermissionInput[];
}

export interface RolePermissionUpsert {
    roleId: number;
    modules: ModulePermissionInput[];
}

export interface UpsertRolePermissionsResult {
    success: boolean;
}

export interface UserRoleAssignment {
    userId: number;
    roleIds: number[];
}
export type UpsertUserRolesRequest = UserRoleAssignment;

// ================================= Post =================================

export interface PostDto {
    id: number;
    authorId: number;
    authorName?: string;
    coverMediaId?: number;
    title: string;
    slug: string;
    summary: string;
    content: string;
    status: string;
    readingTimeMinutes: number;
    viewCount: number;
    saveCount?: number;
    readingProgress?: number;
    isFeatured: boolean;
    publishedAt: string | null;
    createdAt: string;
    updatedAt: string;
    contentType?: string;
    category?: CategoryProfileMessage;
    tags: TagProfileMessage[];
    series: SeriesProfileMessage[];
    seoTitle?: string;
    seoDescription?: string;
    /** Only in the list of deleted posts. */
    deletedAt?: string;
}

export interface PostRevision {
    id: number;
    postId: number;
    revisionNumber: number;
    editorId?: number;
    editorName?: string;
    title: string;
    createdAt: string;
    summary?: string;
    content?: string;
    seoTitle?: string;
    seoDescription?: string;
}

export interface PostLookup {
    id?: number;
    slug?: string;
}
export type GetPostRequest = PostLookup;

export interface PostDetail {
    post: PostDto;
}
export type GetPostResponse = PostDetail;

export interface PublicPostParams {
    before?: string;
    after?: string;
    limit?: number;
    status?: string;
    categoryId?: number;
    authorId?: number;
    search?: string;
    tagId?: number;
    categorySlug?: string;
    tagSlug?: string;
    seriesId?: number;
    isFeatured?: boolean;
    sortBy?: "newest" | "oldest" | "popular" | "reading-time" | "relevance";
    minReadingTime?: number;
    maxReadingTime?: number;
    categorySlugs?: string[];
    tagSlugs?: string[];
    publishedSince?: string;
    readingTimeRanges?: string[];
}
export type ListPostsRequest = PublicPostParams;

export interface PublicPostCatalog {
    posts: PostDto[];
    totalCount: number;
    before?: string | null;
    after?: string | null;
}
export type ListPostsResponse = PublicPostCatalog;

export interface PostParams {
    before?: string;
    after?: string;
    limit?: number;
    search?: string;
    authorIds?: number[];
    categoryIds?: number[];
    statuses?: string[];
    isFeatured?: boolean;
    tagIds?: number[];
    seriesIds?: number[];
    createdAtFrom?: string;
    createdAtTo?: string;
    publishedAtFrom?: string;
    publishedAtTo?: string;
}
export type AdminListPostsRequest = PostParams;

export interface PostCatalog {
    posts: PostDto[];
    before: string | null;
    after: string | null;
    totalCount: number;
}
export type AdminListPostsResponse = PostCatalog;

export interface PostCreation {
    authorId?: number;
    categoryId: number;
    title: string;
    slug: string;
    summary?: string;
    content: string;
    contentType?: string;
    tagIds?: number[];
    isFeatured?: boolean;
    seriesIds?: number[];
    coverMediaId?: number;
    seoTitle?: string;
    seoDescription?: string;
    publishAt?: string;
}
export type CreatePostRequest = PostCreation;
export type CreatePostResponse = PostDetail;

export interface PostUpdate {
    id: number;
    categoryId?: number;
    title?: string;
    slug?: string;
    summary?: string;
    content?: string;
    status?: string;
    tagIds?: number[];
    isFeatured?: boolean;
    seriesIds?: number[];
    coverMediaId?: number;
    seoTitle?: string;
    seoDescription?: string;
    publishAt?: string;
}
export type UpdatePostRequest = PostUpdate;
export type UpdatePostResponse = PostDetail;

export interface DeletePostResult {
    success: boolean;
}

export interface BatchDeletion {
    ids: number[];
}
export type DeleteManyRequest = BatchDeletion;

export interface PostTarget {
    id: number;
}

export interface PostActionResult {
    success: boolean;
}
export type PostInteractionResponse = PostActionResult;

export type SavedPostIdsQuery = object;

export interface SavedPostIds {
    postIds: number[];
}
export type SavedPostIdsResponse = SavedPostIds;

// =============================== Comment ===============================

export type CommentStatus = "pending" | "approved" | "spam" | "rejected";

export interface CommentDto {
    id: number;
    postId: number;
    userId: number;
    content: string;
    status: CommentStatus;
    createdAt: string;
    parentId?: number;
    authorName?: string;
    authorEmail?: string;
    postTitle?: string;
    postSlug?: string;
    updatedAt?: string;
    likeCount?: number;
    liked?: boolean;
    editedAt?: string;
    replies?: CommentDto[];
    isRemoved?: boolean;
    /** Only for moderators. */
    reportCount?: number;
    reportReasons?: string[];
}

export interface CommentLikeResult {
    likeCount?: number;
    liked?: boolean;
}

export interface CommentCreation {
    postId: number;
    userId?: number;
    content: string;
    parentId?: number;
}
export type CreateCommentRequest = CommentCreation;

export interface CreatedComment {
    id: number;
    content: string;
    createdAt: string;
    /** "pending" when comments need approval first. */
    status?: CommentStatus;
}
export type CreateCommentResponse = CreatedComment;

export interface CommentParams {
    postId: number;
    before?: string;
    after?: string;
    limit?: number;
}
export type ListCommentsRequest = CommentParams;

export interface CommentCatalog {
    comments: CommentDto[];
    totalCount: number;
    before?: string | null;
    after?: string | null;
}
export type ListCommentsResponse = CommentCatalog;

export interface AdminCommentParams {
    before?: string;
    after?: string;
    limit?: number;
    search?: string;
    status?: CommentStatus;
    reported?: boolean;
    postId?: number;
    createdAtFrom?: string;
    createdAtTo?: string;
}

export interface CommentStatusUpdate {
    id: number;
    status: CommentStatus;
}

export interface CommentBatchStatusUpdate {
    ids: number[];
    status: CommentStatus;
}

export interface CommentDetail {
    comment: CommentDto;
}

export interface CommentModerationResult {
    updatedCount: number;
}

export interface DeleteCommentResult {
    success: boolean;
}

// ============================= Category ===============================

export interface CategoryDto {
    id: number;
    name: string;
    slug: string;
    parentId: number;
    sortOrder: number;
}

export interface CategoryProfileMessage {
    id: number;
    name: string;
    slug: string;
    description: string;
    parentId: number;
    parentName: string;
    sortOrder: number;
    isActive: boolean;
    createdAt: string;
}

export interface CategoryLookup {
    id: number;
}

export interface CategoryCreation {
    name: string;
    slug: string;
    description?: string;
    parentId?: number;
    sortOrder?: number;
}
export type CreateCategoryRequest = CategoryCreation;

export interface CategoryDetail {
    category: CategoryProfileMessage;
}
export type CreateCategoryResponse = CategoryDetail;

export interface CategoryUpdate {
    id: number;
    name?: string;
    slug?: string;
    description?: string;
    parentId?: number;
    sortOrder?: number;
    isActive?: boolean;
}
export type UpdateCategoryRequest = CategoryUpdate;
export type UpdateCategoryResponse = CategoryDetail;

export interface CategoryCatalog {
    categories: CategoryProfileMessage[];
    before?: string | null;
    after?: string | null;
}
export type ListCategoriesResponse = CategoryCatalog;

export interface CategoryParams {
    before?: string;
    after?: string;
    limit?: number;
    search?: string;
    isActive?: boolean;
    createdAtFrom?: string;
    createdAtTo?: string;
}
export type ListCategoriesRequest = CategoryParams;

export interface DeleteCategoryResult {
    success: boolean;
}

// ================================= Tag =================================

export interface TagDto {
    id: number;
    name: string;
    slug: string;
}

export interface TagProfileMessage {
    id: number;
    name: string;
    slug: string;
    description: string;
    isActive: boolean;
    createdAt: string;
}

export interface TagLookup {
    id: number;
}

export interface TagCreation {
    name: string;
    slug: string;
    description?: string;
}
export type CreateTagRequest = TagCreation;

export interface TagDetail {
    tag: TagProfileMessage;
}
export type CreateTagResponse = TagDetail;

export interface TagUpdate {
    id: number;
    name?: string;
    slug?: string;
    description?: string;
    isActive?: boolean;
}
export type UpdateTagRequest = TagUpdate;
export type UpdateTagResponse = TagDetail;

export interface TagCatalog {
    tags: TagProfileMessage[];
    before?: string | null;
    after?: string | null;
}
export type ListTagsResponse = TagCatalog;

export interface TagParams {
    before?: string;
    after?: string;
    limit?: number;
    search?: string;
    isActive?: boolean;
    createdAtFrom?: string;
    createdAtTo?: string;
}
export type ListTagsRequest = TagParams;

export interface DeleteTagResult {
    success: boolean;
}

// ================================ Series ===============================

export interface SeriesProfileMessage {
    id: number;
    title: string;
    slug: string;
    description: string;
    coverMediaId: number;
    isActive: boolean;
    createdAt: string;
    /** Public posts only. */
    postCount?: number;
}

export interface SeriesLookup {
    id: number;
}

export interface SeriesCreation {
    title: string;
    slug: string;
    description?: string;
    coverMediaId?: number;
}
export type CreateSeriesRequest = SeriesCreation;

export interface SeriesDetail {
    series: SeriesProfileMessage;
}
export type CreateSeriesResponse = SeriesDetail;

export interface SeriesUpdate {
    id: number;
    title?: string;
    slug?: string;
    description?: string;
    coverMediaId?: number;
    isActive?: boolean;
}
export type UpdateSeriesRequest = SeriesUpdate;
export type UpdateSeriesResponse = SeriesDetail;

export interface SeriesCatalog {
    series: SeriesProfileMessage[];
    before: string | null;
    after: string | null;
}
export type ListSeriesResponse = SeriesCatalog;

export interface SeriesParams {
    before?: string;
    after?: string;
    limit?: number;
    search?: string;
    isActive?: boolean;
    createdAtFrom?: string;
    createdAtTo?: string;
}
export type ListSeriesRequest = SeriesParams;

export interface DeleteSeriesResult {
    success: boolean;
}

// ================================ Media ================================

export interface UploadedFile {
    id: number;
    url: string;
    fileName: string;
    mimeType: string;
    fileSize: number;
}
export type UploadFileResponse = UploadedFile;

export interface FileDetail {
    id: number;
    url: string;
    fileName: string;
    mimeType: string;
    fileSize: number;
    width: number;
    height: number;
    altText: string;
    caption: string;
}
export type GetFileResponse = FileDetail;

export interface FileLookup {
    id: number;
}

export interface FileParams {
    before?: string;
    after?: string;
    limit?: number;
    search?: string;
    mimeType?: string;
    uploaderId?: number;
    createdAtFrom?: string;
    createdAtTo?: string;
}

export interface FileCatalog {
    files: FileDetail[];
    before: string | null;
    after: string | null;
}

export interface DeleteFileResult {
    success: boolean;
}

// ============================ Notification =============================

export interface TelegramConnectToken {
    token: string;
    expiresAt: string;
    botUsername: string;
    connectUrl: string;
}
export type GenerateConnectTokenResponse = TelegramConnectToken;

export interface TelegramAccountSummary {
    isConnected: boolean;
    isActive: boolean;
    telegramUserId: number;
    telegramUsername: string;
    firstName: string;
    connectedAt: string;
    subscribedAt: string;
    unsubscribedAt: string;
}
export type GetTelegramAccountResponse = TelegramAccountSummary;

export type TelegramTokenTarget = object;

export type TelegramAccountQuery = object;

export interface TelegramActionResult {
    success: boolean;
}

export interface TelegramSubscriberProfile {
    id: number;
    userId: number;
    telegramUserId: number;
    telegramUsername: string;
    firstName: string;
    lastName: string;
    languageCode: string;
    isActive: boolean;
    subscribedAt: string;
    unsubscribedAt: string;
    createdAt: string;
    updatedAt: string;
}

export interface TelegramSubscriberCatalog {
    subscribers: TelegramSubscriberProfile[];
    before: string | null;
    after: string | null;
}

export interface NewsletterSubscriptionRequest {
    email: string;
}

export interface NewsletterSubscriptionResult {
    success: boolean;
    alreadySubscribed: boolean;
    subscribedAt: string;
    confirmationSent?: boolean;
}

export interface NewsletterUnsubscriptionRequest {
    token: string;
}

export interface NewsletterActionResult {
    success: boolean;
}

export interface SubscriberParams {
    before?: string;
    after?: string;
    limit?: number;
    search?: string;
    isActive?: boolean;
    subscribedAtFrom?: string;
    subscribedAtTo?: string;
}

export interface SubscriberProfile {
    id: number;
    email: string;
    isActive: boolean;
    subscribedAt: string;
    unsubscribedAt: string;
    createdAt: string;
    updatedAt: string;
}

export interface SubscriberCatalog {
    subscribers: SubscriberProfile[];
    before: string | null;
    after: string | null;
}

export interface ApiResult<T> {
    data: T;
    hasError: boolean;
    errors: string[];
}

export interface RequestOptions {
    params?: Record<string, string | number | boolean | undefined | null>;
    headers?: Record<string, string>;
    signal?: AbortSignal;
}

export interface ApiResponse<T> {
    data: T;
    status: number;
    ok: boolean;
}

export interface RequestInternals {
    method: string;
    path: string;
    url: string;
    headers: Record<string, string>;
    signal?: AbortSignal;
    bodyContent?: string | FormData;
}

export interface AuthRefreshTokenResponse {
    accessToken: string;
    refreshToken: string;
    expiresIn: number;
}

export const ACCESS_TOKEN_KEY = "access_token";
export const REFRESH_TOKEN_KEY = "refresh_token";

export type HttpMethod = "POST" | "PUT" | "PATCH" | "DELETE";

export interface MutationOptions {
    auth?: boolean;
    requestOptions?: RequestOptions;
}
