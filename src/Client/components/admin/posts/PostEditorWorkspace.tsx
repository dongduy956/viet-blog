"use client";

import { type ChangeEvent, useCallback, useEffect, useMemo, useRef, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import {
  Alert,
  App,
  Button,
  Dropdown,
  Form,
  Input,
  Segmented,
  Select,
  Skeleton,
  Switch,
  Tag,
  Tooltip,
} from "antd";
import {
  ArrowLeftOutlined,
  BranchesOutlined,
  ClockCircleOutlined,
  EditOutlined,
  EllipsisOutlined,
  ExportOutlined,
  EyeOutlined,
  FileTextOutlined,
  FolderOpenOutlined,
  HistoryOutlined,
  InboxOutlined,
  PictureOutlined,
  ScheduleOutlined,
  SearchOutlined,
  RollbackOutlined,
  SettingOutlined,
  SyncOutlined,
  SaveOutlined,
  SendOutlined,
  StarOutlined,
} from "@ant-design/icons";
import { MarkdownEditor } from "@/components/admin/MarkdownEditor";
import { useImageUpload } from "@/hooks/useImageUpload";
import { AdminStatusBadge } from "@/components/admin/ui";
import { useLanguage } from "@/contexts/LanguageContext";
import { ACTION_BITS, canManagePost, hasPermission } from "@/app/admin/_layout/permissions";
import { useCurrentAdminAccess } from "@/app/admin/_layout/useAdminAccess";
import { taxonomySections } from "@/app/admin/_layout/taxonomy";
import type { PostRevision } from "@/libs/api";
import { ApiError, getApiErrorMessage } from "@/libs/api/base";
import { plainExcerpt } from "@/libs/seo";
import { readDraft, removeDraft, storeDraft, type StoredDraft } from "@/services/postDrafts";
import {
  useAdminPostById,
  useCreatePost,
  useUpdatePost,
} from "@/services/postService";
import { useCategories } from "@/services/categoryService";
import { useTags } from "@/services/tagService";
import { useSeries } from "@/services/seriesService";
import {
  buildCategoryOptions,
  buildSeriesOptions,
  buildTagOptions,
  hasPostEditorUnsavedChanges,
  mapFormValuesToCreatePayload,
  mapFormValuesToUpdatePayload,
  mapPostToFormValues,
  postState,
  publicationTime,
  resolveSeriesDisplayLabel,
  resolveTagDisplayLabel,
  slugifyTitle,
  statusAfterSave,
  type PostFormValues,
  type PostSaveAction,
} from "@/services/postFormHelpers";

import { CoverField } from "./CoverField";
import { ArticleContent, PostPreview } from "./PostPreview";
import { RevisionsDrawer } from "./RevisionsDrawer";
import { ScheduleField } from "./ScheduleField";
import styles from "./editor.module.css";

export interface PostEditorWorkspaceProps {
  mode: "create" | "edit";
  postId?: string;
}

const DEFAULT_CREATE_VALUES: PostFormValues = {
  title: "",
  slug: "",
  summary: "",
  content: "",
  status: "draft",
  categoryId: undefined,
  tagIds: [],
  seriesIds: [],
  isFeatured: false,
  seoTitle: "",
  seoDescription: "",
};

const AUTOSAVE_DELAY_MS = 1500;

const PROPERTY_FIELD_NAMES = new Set([
  "slug",
  "categoryId",
  "seriesIds",
  "tagIds",
  "isFeatured",
  "coverMediaId",
  "seoTitle",
  "seoDescription",
  "publishAt",
]);

function MoreActions({ disabled, onHistory, onArchive }: { disabled: boolean; onHistory: () => void; onArchive?: () => void }) {
  const vi = useLanguage().locale === "vi";
  return (
    <Dropdown trigger={["click"]} placement="bottomRight" disabled={disabled} menu={{ items: [
      { key: "history", icon: <HistoryOutlined />, label: vi ? "Lịch sử phiên bản" : "Version history", onClick: onHistory },
      ...(onArchive ? [{ key: "archive", icon: <InboxOutlined />, label: vi ? "Lưu trữ bài viết" : "Archive post", onClick: onArchive }] : []),
    ] }}>
      <Button className={styles.more} icon={<EllipsisOutlined />} aria-label={vi ? "Thao tác khác" : "More actions"} />
    </Dropdown>
  );
}

export function PostEditorWorkspace({ mode, postId }: PostEditorWorkspaceProps) {
  const router = useRouter();
  const { message, modal } = App.useApp();
  const { dict, locale } = useLanguage();
  const [previewOpen, setPreviewOpen] = useState(false);
  const [historyOpen, setHistoryOpen] = useState(false);
  const access = useCurrentAdminAccess();

  const canPublish = hasPermission(access, "posts", ACTION_BITS.publish);
  const canUploadImages = hasPermission(access, "media", ACTION_BITS.create);
  // Saving waits for uploads, otherwise the saved post would miss the images.
  const { upload: uploadImages, uploading: uploadingContent } = useImageUpload();
  const [uploadingCover, setUploadingCover] = useState(false);
  const uploadingImages = uploadingContent || uploadingCover;

  const {
    data: postData,
    error: postError,
    isLoading: loadingPost,
    mutate,
  } = useAdminPostById(mode === "edit" ? postId : null);
  const post = postData?.post ?? null;
  const canEdit =
    mode === "create"
      ? hasPermission(access, "posts", ACTION_BITS.create)
      : canManagePost(access, post ?? {}, ACTION_BITS.update);
  const isReadOnly = !canEdit;

  const taxonomyTarget = taxonomySections(access, locale)[0]?.href;
  const pickerConfig = { revalidateOnFocus: canEdit && !!taxonomyTarget };
  const { data: categoriesData } = useCategories(undefined, undefined, 100, pickerConfig, canEdit);
  const { data: tagsData } = useTags(undefined, undefined, 100, pickerConfig, canEdit);
  const { data: seriesData } = useSeries(undefined, undefined, 100, pickerConfig);

  const { trigger: createTrigger, isMutating: creating } = useCreatePost();
  const { trigger: updateTrigger, isMutating: updating } = useUpdatePost();

  const [form] = Form.useForm<PostFormValues>();
  const watchedValues = Form.useWatch([], form);

  const [initialSnapshot, setInitialSnapshot] = useState<PostFormValues>(
    DEFAULT_CREATE_VALUES,
  );
  const [slugManuallyEdited, setSlugManuallyEdited] = useState(mode === "edit");
  const [mobileTab, setMobileTab] = useState<"content" | "properties">("content");
  const [submittingMode, setSubmittingMode] = useState<PostSaveAction | null>(null);
  const hydratedKeyRef = useRef<string | null>(null);
  const userId = access?.userId ?? 0;
  // Read once: what is typed from now on replaces the stored copy, but the person can still bring this one back.
  const [earlierDraft, setEarlierDraft] = useState<StoredDraft | null>(() => readDraft(userId, postId));
  const [autosave, setAutosave] = useState<{ at: number } | "failed" | null>(null);

  const isEditReady = mode === "create" || Boolean(post);

  const currentValues: PostFormValues = useMemo(
    () => ({
      ...initialSnapshot,
      ...(watchedValues ?? {}),
    }),
    [initialSnapshot, watchedValues],
  );

  const wordCount = useMemo(() => currentValues.content?.match(/\S+/g)?.length ?? 0, [currentValues.content]);

  const hasUnsavedChanges = useMemo(() => {
    if (!isEditReady || isReadOnly) return false;
    return hasPostEditorUnsavedChanges(initialSnapshot, currentValues);
  }, [initialSnapshot, currentValues, isEditReady, isReadOnly]);

  // Hydrate form when editing post loads (avoid overwriting unsaved user edits on focus revalidation)
  useEffect(() => {
    if (mode === "create") {
      if (hydratedKeyRef.current !== "create") {
        hydratedKeyRef.current = "create";
        form.setFieldsValue(DEFAULT_CREATE_VALUES);
        setInitialSnapshot(DEFAULT_CREATE_VALUES);
      }
      return;
    }

    if (!post) return;
    const key = `${post.id}:${post.updatedAt ?? ""}`;
    if (hydratedKeyRef.current === key) return;
    if (
      hydratedKeyRef.current !== null &&
      hasPostEditorUnsavedChanges(initialSnapshot, currentValues)
    ) {
      return;
    }

    const mapped = mapPostToFormValues(post);
    hydratedKeyRef.current = key;
    form.setFieldsValue(mapped);
    setInitialSnapshot(mapped);
    setSlugManuallyEdited(true);
  }, [mode, post, form, initialSnapshot, currentValues]);

  // Keep the text in this browser, in case the tab or the connection is lost before it is saved.
  useEffect(() => {
    if (!hasUnsavedChanges) return;
    const timer = setTimeout(() => {
      const at = Date.now();
      const stored = storeDraft(userId, postId, { values: currentValues, savedAt: at, baseUpdatedAt: post?.updatedAt ?? "" });
      setAutosave(stored ? { at } : "failed");
    }, AUTOSAVE_DELAY_MS);
    return () => clearTimeout(timer);
  }, [hasUnsavedChanges, currentValues, userId, postId, post?.updatedAt]);

  const forgetDraft = useCallback(() => {
    removeDraft(userId, postId);
    setEarlierDraft(null);
    setAutosave(null);
  }, [userId, postId]);

  const recovery = earlierDraft && isEditReady && canEdit &&
    hasPostEditorUnsavedChanges(initialSnapshot, { ...initialSnapshot, ...earlierDraft.values }) ? earlierDraft : null;
  const restoreDraft = () => {
    if (!recovery) return;
    form.setFieldsValue(recovery.values);
    setSlugManuallyEdited(true);
    setEarlierDraft(null);
  };

  // Warn browser tab close/refresh when unsaved changes exist
  useEffect(() => {
    if (!hasUnsavedChanges) return;
    const handleBeforeUnload = (event: BeforeUnloadEvent) => {
      event.preventDefault();
      event.returnValue = "";
    };
    window.addEventListener("beforeunload", handleBeforeUnload);
    return () => window.removeEventListener("beforeunload", handleBeforeUnload);
  }, [hasUnsavedChanges]);

  const categoryOptions = useMemo(
    () => buildCategoryOptions(categoriesData?.categories, post?.category),
    [categoriesData?.categories, post?.category],
  );

  const tagOptions = useMemo(
    () => buildTagOptions(tagsData?.tags, post?.tags),
    [tagsData?.tags, post?.tags],
  );

  const tagMap = useMemo(() => {
    const map = new Map<number, string>();
    tagOptions.forEach((opt) => map.set(opt.value, opt.name ?? ""));
    return map;
  }, [tagOptions]);

  const seriesOptions = useMemo(
    () => buildSeriesOptions(seriesData?.series, post?.series),
    [seriesData?.series, post?.series],
  );

  const seriesMap = useMemo(() => {
    const map = new Map<number, string>();
    seriesOptions.forEach((opt) => map.set(opt.value, opt.title ?? ""));
    return map;
  }, [seriesOptions]);

  const handleTitleChange = useCallback(
    (event: ChangeEvent<HTMLTextAreaElement>) => {
      if (slugManuallyEdited || isReadOnly) return;
      const nextSlug = slugifyTitle(event.target.value);
      form.setFieldValue("slug", nextSlug);
    },
    [slugManuallyEdited, isReadOnly, form],
  );

  const handleBack = useCallback(() => {
    if (hasUnsavedChanges) {
      modal.confirm({
        title: dict.admin.unsavedTitle,
        content: dict.adminPosts.unsavedChangesConfirm,
        okText: dict.admin.discardChanges,
        cancelText: dict.admin.stayOnPage,
        okButtonProps: { danger: true },
        onOk: () => {
          forgetDraft();
          router.push("/admin/posts");
        },
      });
      return;
    }
    router.push("/admin/posts");
  }, [hasUnsavedChanges, modal, dict, router, forgetDraft]);

  const handleSave = useCallback(
    async (action: PostSaveAction) => {
      if (isReadOnly || submittingMode) return;
      setSubmittingMode(action);
      try {
        const validated = await form.validateFields();
        const payloadValues: PostFormValues = {
          ...validated,
          status: statusAfterSave(action, initialSnapshot.status),
          publishAt: publicationTime(action, validated.publishAt, post ? postState(post) : "draft"),
        };

        if (mode === "edit" && postId) {
          const result = await updateTrigger(
            mapFormValuesToUpdatePayload(postId, payloadValues),
          );
          const nextSnapshot = result?.post
            ? mapPostToFormValues(result.post)
            : { ...payloadValues };
          if (result?.post) {
            hydratedKeyRef.current = `${result.post.id}:${result.post.updatedAt ?? ""}`;
          }
          setInitialSnapshot(nextSnapshot);
          form.setFieldsValue(nextSnapshot);
          forgetDraft();
          message.success(dict.adminPosts.updateSuccess);
          if (result?.post) {
            void mutate(result, { revalidate: false });
          } else {
            void mutate();
          }
        } else {
          const result = await createTrigger(
            mapFormValuesToCreatePayload(payloadValues),
          );
          setInitialSnapshot(payloadValues);
          forgetDraft();
          message.success(dict.adminPosts.createSuccess);
          if (result?.post?.id) {
            router.replace(`/admin/posts/${result.post.id}`);
          } else {
            router.push("/admin/posts");
          }
        }
      } catch (err: unknown) {
        if (err && typeof err === "object" && "errorFields" in err) {
          const errorFields = (
            err as { errorFields?: Array<{ name?: Array<string | number> }> }
          ).errorFields;
          const firstField = String(errorFields?.[0]?.name?.[0] ?? "");
          if (PROPERTY_FIELD_NAMES.has(firstField)) {
            setMobileTab("properties");
          } else if (firstField) {
            setMobileTab("content");
          }
          if (firstField) {
            requestAnimationFrame(() => {
              form.scrollToField(firstField, { block: "center", focus: true });
            });
          }
          return;
        }

        if (err instanceof ApiError && err.status === 409) {
          const conflictMessage = dict.adminPosts.slugConflict;
          form.setFields([{ name: "slug", errors: [conflictMessage] }]);
          setMobileTab("properties");
          requestAnimationFrame(() => form.scrollToField("slug", { block: "center", focus: true }));
          message.error(conflictMessage);
          return;
        }

        message.error(getApiErrorMessage(err, dict.common.errorOccurred));
      } finally {
        setSubmittingMode(null);
      }
    },
    [
      isReadOnly,
      submittingMode,
      initialSnapshot.status,
      post,
      forgetDraft,
      form,
      mode,
      postId,
      updateTrigger,
      createTrigger,
      message,
      dict,
      mutate,
      router,
    ],
  );

  // Loading state in edit mode
  if (mode === "edit" && loadingPost && !post) {
    return (
      <div className="space-y-5">
        <div className="flex items-center justify-between gap-3 rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-card)] px-4 py-3">
          <Skeleton.Button active size="medium" />
          <div className="flex items-center gap-2">
            <Skeleton.Button active size="medium" />
            <Skeleton.Button active size="medium" />
          </div>
        </div>
        <div className="grid grid-cols-1 lg:grid-cols-[minmax(0,1fr)_320px] gap-6">
          <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-card)] p-6 space-y-4">
            <Skeleton active paragraph={{ rows: 10 }} />
          </div>
          <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--surface-card)] p-5 space-y-4">
            <Skeleton active paragraph={{ rows: 7 }} />
          </div>
        </div>
      </div>
    );
  }

  // 404 or load failure in edit mode
  if (mode === "edit" && !loadingPost && !post) {
    const isNotFound =
      (postError instanceof ApiError && postError.status === 404) || !postError;
    return (
      <div className="max-w-2xl mx-auto py-8 space-y-4">
        <Alert
          type="error"
          showIcon
          title={isNotFound ? dict.adminPosts.notFound : dict.adminPosts.loadError}
          description={
            postError
              ? getApiErrorMessage(postError, dict.adminPosts.loadError)
              : undefined
          }
          className="!rounded-xl"
        />
        <div className="flex flex-wrap items-center gap-2">
          {!isNotFound && <Button onClick={() => void mutate()}>{dict.admin.refresh}</Button>}
          <Link
            href="/admin/posts"
            className="inline-flex items-center gap-2 min-h-[44px] sm:min-h-[36px] px-3.5 rounded-lg border border-[var(--border-subtle)] !bg-[var(--surface-card)] hover:!bg-[var(--surface-muted)] text-xs font-medium !text-[var(--foreground)] transition-colors no-underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#235c52] dark:focus-visible:ring-[#34d399]"
          >
            <ArrowLeftOutlined className="text-xs" />
            <span>{dict.adminPosts.backToList}</span>
          </Link>
        </div>
      </div>
    );
  }

  const state = post ? postState(post) : "draft";
  const isCurrentPublished = state === "published" || state === "scheduled";
  const scheduling = state !== "published" && !!currentValues.publishAt;
  const isMutating = creating || updating || submittingMode !== null;
  const locked = isReadOnly || isMutating;
  const t = dict.adminPosts;
  const vi = locale === "vi";
  const category = categoryOptions.find(item => item.value === Number(currentValues.categoryId))?.label;
  const article = { values: currentValues, category: isReadOnly ? post?.category?.name : category, author: post?.authorName };
  const states = {
    draft: { tone: "warning", label: dict.admin.draft },
    scheduled: { tone: "info", label: vi ? "Đã lên lịch" : "Scheduled" },
    published: { tone: "success", label: vi ? "Đã xuất bản" : "Published" },
    archived: { tone: "neutral", label: vi ? "Đã lưu trữ" : "Archived" },
  } as const;
  const publishLabel = state === "published" ? t.saveChanges
    : !scheduling ? t.publishNow
    : state === "scheduled" ? t.saveChanges : vi ? "Lên lịch đăng" : "Schedule";
  const askToArchive = () => modal.confirm({
    title: vi ? "Lưu trữ bài viết này?" : "Archive this post?",
    content: vi
      ? "Các thay đổi sẽ được lưu. Độc giả không xem được bài, nhưng bài vẫn còn trong danh sách để bạn xuất bản lại."
      : "Your changes will be saved. Readers cannot see the post, and you can publish it again at any time.",
    okText: vi ? "Lưu trữ" : "Archive",
    cancelText: dict.common.cancel,
    onOk: () => handleSave("archive"),
  });
  const applyRevision = (revision: PostRevision) => {
    form.setFieldsValue({
      title: revision.title, summary: revision.summary ?? "", content: revision.content ?? "",
      seoTitle: revision.seoTitle ?? "", seoDescription: revision.seoDescription ?? "",
    });
    setHistoryOpen(false);
    message.info(vi ? "Đã nạp phiên bản cũ vào trình soạn. Hãy lưu để áp dụng." : "The old version is in the editor. Save to apply it.");
  };
  const saveDraft = () => {
    if (!isCurrentPublished) {
      void handleSave("draft");
      return;
    }
    modal.confirm({
      title: vi ? "Chuyển bài viết về bản nháp?" : "Move this post to drafts?",
      content: vi
        ? "Các thay đổi sẽ được lưu. Độc giả sẽ không xem được bài cho đến khi bạn xuất bản lại."
        : "Your changes will be saved. Readers will no longer see the post until you publish it again.",
      okText: vi ? "Chuyển về nháp" : "Move to drafts",
      cancelText: dict.common.cancel,
      okButtonProps: { danger: true },
      onOk: () => handleSave("draft"),
    });
  };

  return (
    <div className={styles.workspace}>
      <button type="button" className={styles.back} onClick={handleBack} disabled={isMutating}>
        <ArrowLeftOutlined /> {t.backToList}
      </button>

      <header className={styles.header}>
        <div className={styles.heading}>
          <h1>{mode === "create" ? t.createTitle : isReadOnly ? (vi ? "Chi tiết bài viết" : "Post details") : t.editTitle}</h1>
          <AdminStatusBadge
            tone={states[state].tone}
            label={states[state].label}
          />
          {hasUnsavedChanges && (
            <span className={styles.unsaved}>
              {vi ? "Chưa lưu" : "Unsaved"}
              {autosave === "failed"
                ? (vi ? " · không giữ được bản tạm trên trình duyệt" : " · this browser could not keep a copy")
                : autosave && ` · ${vi ? "bản tạm trên trình duyệt lúc" : "copy in this browser at"} ${new Date(autosave.at).toLocaleTimeString(locale, { hour: "2-digit", minute: "2-digit" })}`}
            </span>
          )}
        </div>
        <div className={styles.actions}>
          {state === "published" && post?.slug && (
            <Tooltip title={t.viewPublic}>
              <Link href={`/posts/${post.slug}`} target="_blank" rel="noopener noreferrer" aria-label={t.viewPublic}>
                <ExportOutlined />
              </Link>
            </Tooltip>
          )}
          {!isReadOnly && (
            <>
              <Button icon={<EyeOutlined />} aria-label={vi ? "Xem trước" : "Preview"} onClick={() => setPreviewOpen(true)}>
                <span className={styles.previewLabel}>{vi ? "Xem trước" : "Preview"}</span>
              </Button>
              {canPublish && (
                <Button
                  icon={isCurrentPublished ? <RollbackOutlined /> : <SaveOutlined />}
                  disabled={locked || uploadingImages}
                  loading={submittingMode === "draft"}
                  onClick={saveDraft}
                >
                  {isCurrentPublished ? (vi ? "Về nháp" : "Unpublish") : t.saveDraft}
                </Button>
              )}
              {canPublish ? (
                <Button
                  type="primary"
                  icon={publishLabel === t.saveChanges ? <SaveOutlined /> : scheduling ? <ScheduleOutlined /> : <SendOutlined />}
                  disabled={locked || uploadingImages}
                  loading={submittingMode === "publish"}
                  onClick={() => void handleSave("publish")}
                >
                  {publishLabel}
                </Button>
              ) : (
                <Button
                  type="primary"
                  icon={<SaveOutlined />}
                  disabled={locked || uploadingImages}
                  loading={submittingMode === "keep"}
                  onClick={() => void handleSave("keep")}
                >
                  {initialSnapshot.status === "draft" ? t.saveDraft : t.saveChanges}
                </Button>
              )}
            </>
          )}
          {mode === "edit" && (
            <MoreActions disabled={isMutating || uploadingImages} onHistory={() => setHistoryOpen(true)}
              onArchive={canEdit && canPublish && state !== "archived" ? askToArchive : undefined} />
          )}
        </div>
      </header>

      {isReadOnly && (
        <Alert showIcon type="info" title={dict.admin.readOnlyNotice}
          description={hasPermission(access, "posts", ACTION_BITS.update)
            ? (vi ? "Bạn chỉ sửa được bài do mình viết." : "You can only edit posts that you wrote.") : undefined} />
      )}
      {recovery && (
        <Alert
          showIcon
          type="warning"
          title={vi
            ? `Có bản chưa lưu từ ${new Date(recovery.savedAt).toLocaleString(locale, { dateStyle: "short", timeStyle: "short" })}`
            : `There is an unsaved copy from ${new Date(recovery.savedAt).toLocaleString(locale, { dateStyle: "short", timeStyle: "short" })}`}
          description={<>
            <p className="m-0 mb-3">{post && recovery.baseUpdatedAt && recovery.baseUpdatedAt !== post.updatedAt
            ? (vi ? "Bài viết đã được sửa sau đó. Khôi phục sẽ thay nội dung mới hơn trong trình soạn." : "The post was changed after that. Restoring replaces the newer text in the editor.")
            : (vi ? "Bản này chỉ nằm trên trình duyệt của bạn." : "This copy exists only in your browser.")}</p>
            <div className="flex flex-wrap gap-2">
              <Button type="primary" onClick={restoreDraft}>{vi ? "Khôi phục" : "Restore"}</Button>
              <Button onClick={forgetDraft}>{vi ? "Bỏ bản này" : "Discard"}</Button>
            </div>
          </>}
        />
      )}
      <Segmented<"content" | "properties">
        className={styles.mobileTabs}
        block
        value={mobileTab}
        onChange={setMobileTab}
        options={[
          { label: t.tabContent, icon: <FileTextOutlined />, value: "content" },
          { label: t.tabProperties, icon: <SettingOutlined />, value: "properties" },
        ]}
      />

      <Form<PostFormValues>
        form={form}
        layout="vertical"
        disabled={locked}
        initialValues={initialSnapshot}
      >
        <div className={styles.columns} data-tab={mobileTab}>
          <section className={styles.writing}>
            {isReadOnly ? <ArticleContent {...article} /> : (
              <>
                <div className={styles.sectionHeading}>
                  <h2><EditOutlined /> {t.tabContent}</h2>
                  <span className={styles.stats}>
                    {wordCount.toLocaleString(locale)} {vi ? "từ" : "words"}
                    {wordCount > 0 && (
                      <><ClockCircleOutlined /> {Math.ceil(wordCount / 200)} {dict.common.minutes}</>
                    )}
                  </span>
                </div>
                <Form.Item
                  name="title"
                  className={styles.title}
                  rules={[{ required: true, whitespace: true, message: t.titleRequired }]}
                >
                  <Input.TextArea
                    autoSize={{ minRows: 1 }}
                    aria-label={t.titleLabel}
                    aria-required="true"
                    placeholder={t.titlePlaceholder}
                    onChange={handleTitleChange}
                    onPressEnter={event => {
                      event.preventDefault();
                      form.getFieldInstance("summary")?.focus();
                    }}
                  />
                </Form.Item>
                <Form.Item name="summary" label={t.summaryLabel}>
                  <Input.TextArea autoSize={{ minRows: 2, maxRows: 6 }} placeholder={t.summaryPlaceholder} />
                </Form.Item>
                <Form.Item
                  name="content"
                  label={t.contentLabel}
                  rules={[{ required: true, whitespace: true, message: t.contentRequired }]}
                >
                  <MarkdownEditor
                    height="clamp(380px, 52vh, 720px)"
                    readOnly={locked}
                    onUploadImages={canUploadImages ? uploadImages : undefined}
                  />
                </Form.Item>
              </>
            )}
          </section>

          <aside className={styles.properties}>
            {isReadOnly && post ? (
              <section className={styles.card}>
                <div className={styles.sectionHeading}>
                  <h2><SettingOutlined /> {t.tabProperties}</h2>
                </div>
                <dl className={styles.metadata}>
                  <div><dt>{t.slugLabel}</dt><dd>/posts/{post.slug}</dd></div>
                  <div><dt>{t.categoryLabel}</dt><dd>{post.category?.name || dict.common.uncategorized}</dd></div>
                  <div><dt>{t.seriesLabel}</dt><dd>{post.series?.map(s => s.title).join(", ") || "—"}</dd></div>
                  <div><dt>{t.tagsLabel}</dt><dd>{post.tags?.map(tag => "#" + tag.name).join(" ") || "—"}</dd></div>
                  <div><dt>{t.featuredLabel}</dt><dd>{post.isFeatured ? (vi ? "Có" : "Yes") : (vi ? "Không" : "No")}</dd></div>
                </dl>
              </section>
            ) : (
              <>
                <section className={styles.card}>
                  <div className={styles.sectionHeading}>
                    <h2><PictureOutlined /> {vi ? "Ảnh bìa" : "Cover image"}</h2>
                  </div>
                  <Form.Item name="coverMediaId">
                    <CoverField disabled={locked} onUploadingChange={setUploadingCover} />
                  </Form.Item>
                </section>
                {canPublish && state !== "published" && (
                  <section className={styles.card}>
                    <div className={styles.sectionHeading}>
                      <h2><ScheduleOutlined /> {vi ? "Lịch đăng" : "Schedule"}</h2>
                    </div>
                    <Form.Item
                      name="publishAt"
                      label={vi ? "Thời điểm đăng" : "Publication time"}
                      rules={[{
                        validator: (_, value?: string) => !value || new Date(value).getTime() > Date.now()
                          ? Promise.resolve()
                          : Promise.reject(new Error(vi ? "Hãy chọn một thời điểm trong tương lai, hoặc xóa để đăng ngay." : "Choose a moment in the future, or clear the field to publish now.")),
                      }]}
                    >
                      <ScheduleField disabled={locked} />
                    </Form.Item>
                  </section>
                )}
                <section className={styles.card}>
                  <div className={styles.sectionHeading}>
                    <h2><SettingOutlined /> {t.tabProperties}</h2>
                  </div>
                  <Form.Item
                    name="slug"
                    label={vi ? "Đường dẫn bài viết" : "Post URL"}
                    rules={[{ required: true, whitespace: true, message: t.slugRequired }]}
                  >
                    <Input
                      prefix={<span className="text-text-secondary">/posts/</span>}
                      placeholder={t.slugPlaceholder}
                      onChange={() => setSlugManuallyEdited(true)}
                      suffix={
                        <Tooltip title={vi ? "Tạo lại từ tiêu đề" : "Generate from title"}>
                          <button
                            type="button"
                            className={styles.regenerate}
                            disabled={locked || !currentValues.title?.trim()}
                            aria-label={vi ? "Tạo lại từ tiêu đề" : "Generate from title"}
                            onClick={() => {
                              form.setFieldValue("slug", slugifyTitle(currentValues.title ?? ""));
                              setSlugManuallyEdited(false);
                            }}
                          >
                            <SyncOutlined />
                          </button>
                        </Tooltip>
                      }
                    />
                  </Form.Item>
                  <div className={styles.featured}>
                    <StarOutlined />
                    <div>
                      <strong>{t.featuredLabel}</strong>
                      <p>{t.featuredHint}</p>
                    </div>
                    <Form.Item name="isFeatured" valuePropName="checked" noStyle>
                      <Switch aria-label={t.featuredLabel} disabled={locked} />
                    </Form.Item>
                  </div>
                </section>

                <section className={styles.card}>
                  <div className={styles.sectionHeading}>
                    <h2><FolderOpenOutlined /> {t.colTaxonomy}</h2>
                    {taxonomyTarget && (
                      <Link
                        href={taxonomyTarget}
                        target="_blank"
                        rel="noopener noreferrer"
                        prefetch={false}
                        aria-label={vi ? "Quản lý phân loại trong tab mới" : "Manage taxonomy in a new tab"}
                        className="inline-flex min-h-10 items-center gap-1.5 text-sm font-medium text-primary-ink hover:underline"
                      >
                        {vi ? "Quản lý" : "Manage"} <ExportOutlined />
                      </Link>
                    )}
                  </div>
                  <Form.Item
                    name="categoryId"
                    label={t.categoryLabel}
                  >
                    <Select
                      allowClear
                      showSearch
                      optionFilterProp="label"
                      placeholder={dict.adminPosts.categoryPlaceholder}
                      options={categoryOptions}
                      filterOption={(input, option) =>
                        Boolean(
                          String(option?.label ?? "")
                            .toLowerCase()
                            .includes(input.toLowerCase()),
                        )
                      }
                    />
                  </Form.Item>

                  <Form.Item
                    name="seriesIds"
                    label={t.seriesLabel}
                  >
                    <Select
                      mode="multiple"
                      maxTagCount={3}
                      allowClear
                      showSearch
                      optionFilterProp="label"
                      placeholder={dict.adminPosts.seriesPlaceholder}
                      options={seriesOptions}
                      filterOption={(input, option) => {
                        const label = String(option?.label ?? "").toLowerCase();
                        const title = String(option?.title ?? "").toLowerCase();
                        const term = input.toLowerCase();
                        return label.includes(term) || title.includes(term);
                      }}
                      tagRender={(props) => {
                        const { label, value, closable, onClose } = props;
                        return (
                          <Tag
                            closable={closable && !locked}
                            onClose={onClose}
                            className="!rounded-md mr-1 my-0.5 font-medium text-xs !border !border-[var(--border-subtle)] bg-[var(--surface-muted)] text-[var(--foreground)] inline-flex items-center gap-1"
                          >
                            <BranchesOutlined className="text-[10px]" />
                            <span>
                              {resolveSeriesDisplayLabel(value, label, seriesMap)}
                            </span>
                          </Tag>
                        );
                      }}
                    />
                  </Form.Item>

                  <Form.Item
                    name="tagIds"
                    label={t.tagsLabel}
                  >
                    <Select
                      mode="multiple"
                      maxTagCount={3}
                      allowClear
                      showSearch
                      optionFilterProp="label"
                      placeholder={dict.adminPosts.tagsPlaceholder}
                      options={tagOptions}
                      filterOption={(input, option) => {
                        const label = String(option?.label ?? "").toLowerCase();
                        const name = String(option?.name ?? "").toLowerCase();
                        const term = input.toLowerCase();
                        return label.includes(term) || name.includes(term);
                      }}
                      tagRender={(props) => {
                        const { label, value, closable, onClose } = props;
                        return (
                          <Tag
                            closable={closable && !locked}
                            onClose={onClose}
                            className="!rounded-md mr-1 my-0.5 font-medium text-xs !border !border-emerald-200 dark:!border-emerald-800/60 bg-[var(--primary-light)] text-[#235c52] dark:text-[#34d399]"
                          >
                            {resolveTagDisplayLabel(value, label, tagMap)}
                          </Tag>
                        );
                      }}
                    />
                  </Form.Item>
                </section>

                <section className={styles.card}>
                  <div className={styles.sectionHeading}>
                    <h2><SearchOutlined /> {vi ? "Hiển thị trên Google" : "Search appearance"}</h2>
                  </div>
                  <Form.Item name="seoTitle" label={vi ? "Tiêu đề SEO" : "SEO title"}
                    extra={vi ? "Nên dưới 60 ký tự. Để trống để dùng tiêu đề bài." : "Best below 60 characters. Leave empty to use the title."}>
                    <Input maxLength={255} showCount placeholder={currentValues.title} />
                  </Form.Item>
                  <Form.Item name="seoDescription" label={vi ? "Mô tả SEO" : "SEO description"}
                    extra={`${vi ? "Nên dưới 160 ký tự. Để trống để dùng tóm tắt." : "Best below 160 characters. Leave empty to use the summary."} (${(currentValues.seoDescription ?? "").length}/500)`}>
                    <Input.TextArea maxLength={500} autoSize={{ minRows: 3, maxRows: 8 }} placeholder={currentValues.summary} />
                  </Form.Item>
                  <div className="rounded-xl bg-(--surface-muted) p-3.5 text-[13px] leading-relaxed wrap-anywhere">
                    <span className="sr-only">{vi ? "Xem trước kết quả tìm kiếm: " : "Preview of the search result: "}</span>
                    <span className="block text-text-secondary">/posts/{currentValues.slug || "…"}</span>
                    <strong className="block text-[15px] text-primary-ink">{currentValues.seoTitle?.trim() || currentValues.title?.trim() || (vi ? "Bài viết chưa có tiêu đề" : "Untitled post")}</strong>
                    <span className="line-clamp-3">{currentValues.seoDescription?.trim() || currentValues.summary?.trim() || plainExcerpt(currentValues.content ?? "") || "…"}</span>
                  </div>
                </section>
              </>
            )}
          </aside>
        </div>
      </Form>
      {historyOpen && postId && <RevisionsDrawer postId={postId} onClose={() => setHistoryOpen(false)} onUse={isReadOnly ? undefined : applyRevision} />}
      {previewOpen && <PostPreview open onClose={() => setPreviewOpen(false)} {...article} />}
    </div>
  );
}
