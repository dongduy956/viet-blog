"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { MediaImage } from "@/components/common/MediaImage";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { App } from "antd";
import {
  ArrowLeftOutlined, ArrowRightOutlined, CameraOutlined, CheckOutlined, LoadingOutlined, UndoOutlined,
} from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import { useAuthSession } from "@/hooks/useAuthSession";
import { useUpdateCurrentUser } from "@/services/userService";
import { getApiErrorMessage, tokenStorage, type CurrentUserProfile, type UpdateCurrentUserRequest } from "@/libs/api";
import { AVATAR_PLACEHOLDER } from "@/libs/publicContent";
import { PublicHeader } from "@/components/public/PublicHeader";
import { PublicFooter } from "@/components/public/PublicFooter";
import { PublicRequestState } from "@/components/public/PublicRequestState";

const primary = "inline-flex min-h-12 cursor-pointer items-center justify-center gap-2 rounded-xl bg-primary! px-6 text-sm font-semibold text-white! transition-colors hover:bg-(--primary-hover)! disabled:cursor-wait disabled:opacity-60";
const input = "mt-2 block w-full rounded-xl border border-(--border-subtle) bg-background px-4 py-3 text-base leading-relaxed outline-none transition-colors focus:border-primary-ink focus:ring-4 focus:ring-(--primary-light) aria-invalid:border-red-500";

function ProfileForm({ user, refresh }: { user: CurrentUserProfile; refresh: () => Promise<unknown> }) {
  const { dict, locale } = useLanguage();
  const t = (vi: string, en: string) => locale === "en" ? en : vi;
  const { message } = App.useApp();
  const router = useRouter();
  const [displayName, setDisplayName] = useState(user.displayName || "");
  const [bio, setBio] = useState(user.bio || "");
  const [avatar, setAvatar] = useState<File | null>(null);
  const [preview, setPreview] = useState("");
  const [broken, setBroken] = useState("");
  const [avatarError, setAvatarError] = useState("");
  const [error, setError] = useState("");
  const [saving, setSaving] = useState(false);
  const picker = useRef<HTMLInputElement>(null);
  const nameInput = useRef<HTMLInputElement>(null);
  const { trigger } = useUpdateCurrentUser();
  const current = preview || user.avatarUrl || AVATAR_PLACEHOLDER;
  const invalidImage = t("Chọn ảnh JPG, PNG hoặc WebP tối đa 5 MB.", "Choose a JPG, PNG or WebP image up to 5 MB.");

  useEffect(() => {
    if (preview) return () => URL.revokeObjectURL(preview);
  }, [preview]);

  function selectAvatar(file: File | null) {
    setError("");
    setPreview("");
    setAvatar(null);
    setAvatarError("");
    if (!file) return;
    if (!["image/jpeg", "image/png", "image/webp"].includes(file.type) || !file.size || file.size > 5 * 1024 * 1024) {
      setAvatarError(invalidImage);
      return;
    }
    setPreview(URL.createObjectURL(file));
    setAvatar(file);
  }

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (saving) return;
    if (!displayName.trim()) {
      setError(t("Vui lòng nhập tên hiển thị.", "Enter a display name."));
      nameInput.current?.focus();
      return;
    }
    if (avatarError) {
      picker.current?.focus();
      return;
    }
    setSaving(true);
    setError("");
    try {
      const payload: UpdateCurrentUserRequest = { displayName: displayName.trim(), bio: bio.trim() };
      if (avatar) {
        payload.avatarFileContent = await new Promise<string>((resolve, reject) => {
          const reader = new FileReader();
          reader.onload = () => resolve(String(reader.result).split(",")[1]);
          reader.onerror = () => reject(new Error(t("Không thể đọc ảnh.", "Unable to read this image.")));
          reader.readAsDataURL(avatar);
        });
        payload.avatarFileName = avatar.name;
        payload.avatarMimeType = avatar.type;
      }
      await trigger(payload);
      await tokenStorage.refreshTokens();
      await refresh();
      message.success(t("Đã lưu thay đổi.", "Profile saved."));
      router.push("/ca-nhan");
    } catch (failure) {
      setError(getApiErrorMessage(failure, t("Không thể lưu hồ sơ. Vui lòng thử lại.", "Unable to save your profile. Please try again.")));
    } finally {
      setSaving(false);
    }
  }

  return (
    <>
      <Link href="/ca-nhan" className="inline-flex min-h-11 items-center gap-2 text-sm font-medium text-text-secondary! hover:text-primary-ink!">
        <ArrowLeftOutlined aria-hidden />{dict.nav.profile}
      </Link>
      <h1 className="mt-2 text-[28px] font-bold tracking-tight sm:text-4xl">{dict.profile.editProfile}</h1>
      <form onSubmit={save} noValidate className="mt-6 grid items-start gap-5 lg:grid-cols-[34%_minmax(0,1fr)] lg:gap-7">
        <section className="min-w-0 overflow-hidden rounded-3xl border border-(--border-subtle) bg-(--surface-card) text-center shadow-2xs">
          <div aria-hidden className="h-28 bg-[url('/images/search-landscape.svg')] bg-cover bg-center sm:h-36 dark:brightness-75" />
          <div className="relative -mt-14 flex flex-col items-center px-5 pb-6 sm:px-7 sm:pb-8">
            <MediaImage src={broken === current ? AVATAR_PLACEHOLDER : current} alt={t("Ảnh đại diện", "Profile photo")}
              width={120} height={120} onError={() => {
                setBroken(current);
                if (preview) setAvatarError(t("Không đọc được ảnh này. Hãy chọn ảnh khác.", "This image could not be opened. Choose another one."));
              }} className="size-28 rounded-full bg-(--surface-card) object-cover shadow-sm ring-4 ring-(--surface-card) sm:size-30" />
            <p className="mt-4 max-w-full text-xl font-bold wrap-anywhere">{displayName.trim() || user.username}</p>
            <p className="mt-1 max-w-full text-sm wrap-anywhere text-text-secondary">@{user.username}</p>
            <label className="relative mt-5 inline-flex min-h-11 cursor-pointer items-center gap-2 rounded-full bg-(--primary-light) px-5 text-sm font-semibold text-primary-ink hover:underline focus-within:ring-2 focus-within:ring-primary-ink">
              <CameraOutlined aria-hidden className="text-base" />{dict.profile.changeAvatar}
              <input ref={picker} type="file" disabled={saving} className="absolute inset-0 w-full cursor-pointer opacity-0" accept="image/jpeg,image/png,image/webp"
                aria-describedby="avatar-help" onChange={event => {
                  const file = event.target.files?.[0];
                  if (file) selectAvatar(file);
                  event.target.value = "";
                }} />
            </label>
            <p id="avatar-help" className="mt-3 text-[13px] text-text-secondary">{t("JPG, PNG hoặc WebP, tối đa 5 MB", "JPG, PNG or WebP, up to 5 MB")}</p>
            {avatarError && <p role="alert" className="mt-2 text-sm text-red-700 dark:text-red-300">{avatarError}</p>}
            {(avatar || avatarError) && <button type="button" onClick={() => selectAvatar(null)} disabled={saving}
              className="mt-1 inline-flex min-h-11 cursor-pointer items-center gap-2 text-sm font-medium text-primary-ink hover:underline">
              <UndoOutlined aria-hidden />{t("Dùng lại ảnh cũ", "Restore previous photo")}
            </button>}
          </div>
        </section>

        <section className="min-w-0 space-y-6 rounded-3xl border border-(--border-subtle) bg-(--surface-card) p-5 shadow-2xs sm:p-8">
          <div>
            <h2 className="text-xl font-bold tracking-tight">{t("Thông tin công khai", "Public information")}</h2>
            <p className="mt-2 text-[15px] leading-relaxed text-text-secondary">
              {t("Tên và ảnh đại diện sẽ xuất hiện bên cạnh bình luận của bạn.", "Your name and profile photo appear alongside your comments.")}
            </p>
          </div>
          <div>
            <label htmlFor="display-name" className="text-sm font-semibold">{t("Tên hiển thị", "Display name")}</label>
            <input id="display-name" ref={nameInput} autoComplete="name" className={input} value={displayName}
              onChange={e => { setDisplayName(e.target.value); setError(""); }} required maxLength={200} disabled={saving}
              aria-invalid={!!error && !displayName.trim()} />
          </div>
          <div>
            <label htmlFor="bio" className="text-sm font-semibold">{t("Giới thiệu", "Bio")}</label>
            <textarea id="bio" className={input + " resize-y"} value={bio} onChange={e => setBio(e.target.value)} rows={5}
              placeholder={t("Chia sẻ đôi điều về bạn và những chủ đề bạn yêu thích…", "Tell readers about yourself and your favorite topics…")}
              maxLength={2000} disabled={saving} />
            <p className="mt-2 text-right text-[13px] text-text-secondary tabular-nums">{bio.length} / 2000</p>
          </div>
          {error && <p role="alert" className="text-sm font-medium wrap-anywhere text-red-700 dark:text-red-300">{error}</p>}
          <div className="flex flex-wrap justify-end gap-3 border-t border-(--border-subtle) pt-5">
            <button type="button" disabled={saving} onClick={() => router.push("/ca-nhan")}
              className="min-h-12 cursor-pointer rounded-xl border border-(--border-subtle) px-5 text-sm font-semibold hover:bg-(--surface-muted)">
              {dict.common.cancel}
            </button>
            <button type="submit" disabled={saving} className={primary + " max-sm:flex-1 max-sm:px-3"}>
              {saving ? <LoadingOutlined aria-hidden /> : <CheckOutlined aria-hidden />}
              {saving ? t("Đang lưu…", "Saving…") : t("Lưu thay đổi", "Save changes")}
            </button>
          </div>
        </section>
      </form>
    </>
  );
}

export default function EditProfilePage() {
  const session = useAuthSession();
  const { dict, locale } = useLanguage();
  return (
    <div className="flex min-h-screen flex-col bg-background text-foreground">
      <PublicHeader />
      <main className="mx-auto w-full max-w-6xl flex-1 px-4 pt-5 pb-14 sm:px-6 sm:pt-8">
        {session.isSessionLoading ? <PublicRequestState loading /> : session.user ? (
          <ProfileForm key={session.user.id} user={session.user} refresh={() => session.mutate()} />
        ) : (
          <section className="mx-auto mt-5 max-w-xl rounded-3xl border border-primary/10 bg-(--primary-light) px-6 py-10 text-center">
            <div aria-hidden className="mx-auto mb-5 h-40 bg-[url('/images/authors-desk.svg')] bg-contain bg-center bg-no-repeat" />
            <h1 className="text-2xl font-bold tracking-tight">{dict.profile.editProfile}</h1>
            <p className="mt-3 text-text-secondary">{locale === "en" ? "Sign in to update your photo, display name and bio." : "Đăng nhập để cập nhật ảnh đại diện, tên hiển thị và giới thiệu của bạn."}</p>
            <Link href="/login?returnUrl=%2Fca-nhan%2Fedit" className={primary + " mt-6"}>{dict.nav.login}<ArrowRightOutlined aria-hidden /></Link>
          </section>
        )}
      </main>
      <PublicFooter />
    </div>
  );
}
