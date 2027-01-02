import type { PostFormValues } from "./postFormHelpers";

/** Text that was typed but not saved on the server. It stays in this browser. */
export interface StoredDraft {
  values: PostFormValues;
  savedAt: number;
  /** Last change of the post when the typing began. Empty for a new post. */
  baseUpdatedAt: string;
}

const PREFIX = "post_draft:";
const MAX_AGE_MS = 30 * 24 * 60 * 60 * 1000;
type Store = Pick<Storage, "getItem" | "setItem" | "removeItem" | "key" | "length">;

const storage = (): Store => window.localStorage;
/** People who share a computer must not see the drafts of each other. */
const keyOf = (userId: number, postId?: string) => `${PREFIX}${userId}:${postId || "new"}`;

function parse(text: string | null): StoredDraft | null {
  try {
    const draft = JSON.parse(text ?? "null") as StoredDraft | null;
    return draft && typeof draft.savedAt === "number" && draft.values && typeof draft.values === "object" ? draft : null;
  } catch {
    return null;
  }
}

/** False when the browser has no room or does not allow storage. */
export function storeDraft(userId: number, postId: string | undefined, draft: StoredDraft, store = storage) {
  // The status is not part of the text. Saving decides about it.
  const values = { ...draft.values };
  delete values.status;
  try {
    store().setItem(keyOf(userId, postId), JSON.stringify({ ...draft, values }));
    return true;
  } catch {
    return false;
  }
}

export function readDraft(userId: number, postId?: string, store = storage, now = Date.now()): StoredDraft | null {
  try {
    const items = store();
    for (let index = items.length - 1; index >= 0; index--) {
      const key = items.key(index);
      if (!key?.startsWith(PREFIX)) continue;
      const draft = parse(items.getItem(key));
      if (!draft || now - draft.savedAt > MAX_AGE_MS) items.removeItem(key);
    }
    return parse(items.getItem(keyOf(userId, postId)));
  } catch {
    return null;
  }
}

export function removeDraft(userId: number, postId?: string, store = storage) {
  try {
    store().removeItem(keyOf(userId, postId));
  } catch {
    // Without storage there is nothing to remove.
  }
}
