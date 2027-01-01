export type JwtPayload = Record<string, unknown>;

// A token about to expire would be refused by the time the request arrives.
const EXPIRY_MARGIN_SECONDS = 30;

function decodeBase64Url(value: string) {
  const normalized = value.replace(/-/g, "+").replace(/_/g, "/");
  const padded = normalized.padEnd(Math.ceil(normalized.length / 4) * 4, "=");
  const binary = atob(padded);
  const bytes = Uint8Array.from(binary, (character) => character.charCodeAt(0));
  return new TextDecoder().decode(bytes);
}

/** Reads the content of a token without checking its signature. Null when it is not a token. */
export function readJwtPayload(token: string): JwtPayload | null {
  try {
    const payload: unknown = JSON.parse(decodeBase64Url(token.split(".")[1] ?? ""));
    return payload && typeof payload === "object" ? payload as JwtPayload : null;
  } catch {
    return null;
  }
}

/** The account a token belongs to. Null for a guest. */
export function tokenUserId(token: string | null): string | null {
  const payload = token ? readJwtPayload(token) : null;
  const id = payload?.nameid ?? payload?.sub ??
    payload?.["http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier"];
  return id ? String(id) : null;
}

export function isTokenExpired(token: string, now = Date.now()): boolean {
  const expiresAt = readJwtPayload(token)?.exp;
  return typeof expiresAt !== "number" || expiresAt - EXPIRY_MARGIN_SECONDS <= now / 1000;
}
