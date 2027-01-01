import {
    ACCESS_TOKEN_KEY,
    ApiResponse,
    ApiResult,
    AuthRefreshTokenResponse,
    REFRESH_TOKEN_KEY,
    RequestInternals,
    RequestOptions,
} from "./types";

export class ApiError<T = ApiResult<never>> extends Error {
    public readonly status: number;
    public readonly body: T;

    constructor(message: string, status: number, body: T) {
        super(message);
        this.name = "ApiError";
        this.status = status;
        this.body = body;
    }
}

export const AUTH_CHANGED_EVENT = "app:auth-changed";

const getAccessToken = () => {
    if (typeof window === "undefined") return null;
    return sessionStorage.getItem(ACCESS_TOKEN_KEY) ?? localStorage.getItem(ACCESS_TOKEN_KEY);
};

const getRefreshToken = () => {
    if (typeof window === "undefined") return null;
    return sessionStorage.getItem(REFRESH_TOKEN_KEY) ?? localStorage.getItem(REFRESH_TOKEN_KEY);
};

const persistTokens = (accessToken: string, refreshToken: string, remember = !sessionStorage.getItem(REFRESH_TOKEN_KEY)) => {
    const storage = remember ? localStorage : sessionStorage;
    const otherStorage = remember ? sessionStorage : localStorage;
    otherStorage.removeItem(ACCESS_TOKEN_KEY);
    otherStorage.removeItem(REFRESH_TOKEN_KEY);
    storage.setItem(ACCESS_TOKEN_KEY, accessToken);
    storage.setItem(REFRESH_TOKEN_KEY, refreshToken);
    window.dispatchEvent(new Event(AUTH_CHANGED_EVENT));
};

const clearTokens = () => {
    localStorage.removeItem(ACCESS_TOKEN_KEY);
    localStorage.removeItem(REFRESH_TOKEN_KEY);
    sessionStorage.removeItem(ACCESS_TOKEN_KEY);
    sessionStorage.removeItem(REFRESH_TOKEN_KEY);
    window.dispatchEvent(new Event(AUTH_CHANGED_EVENT));
};

const redirectToLogin = () => {
    clearTokens();
    setTimeout(() => {
        const isAdminRoute = window.location.pathname.startsWith("/admin");
        const loginPath = isAdminRoute ? "/admin/login" : "/login";
        const returnUrl = `${window.location.pathname}${window.location.search}`;
        // eslint-disable-next-line @next/next/no-location-assign-relative-destination -- Runs outside React, and the reload drops private data still held in memory.
        window.location.href = `${loginPath}?returnUrl=${encodeURIComponent(returnUrl)}`;
    }, 100);
};

let isRefreshing = false;
let refreshPromise: Promise<boolean> | null = null;

const tryRefreshToken = async () => {
    const refreshToken = getRefreshToken();
    if (!refreshToken) return false;

    try {
        const res = await fetch(buildURL("/api/auth/refresh-token"), {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ refreshToken }),
        });
        if (!res.ok) return false;

        const body: ApiResult<AuthRefreshTokenResponse | null> =
            await res.json();
        if (body.hasError || !body.data) return false;

        persistTokens(body.data.accessToken, body.data.refreshToken);
        return true;
    } catch {
        return false;
    } finally {
        isRefreshing = false;
        refreshPromise = null;
    }
};

const ensureTokenRefresh = () => {
    if (!isRefreshing) {
        isRefreshing = true;
        refreshPromise = tryRefreshToken();
    }
    return refreshPromise!;
};

const buildURL = (path: string, params?: RequestOptions["params"]) => {
    return addParams(path, params);
};

const addParams = (url: string, params?: RequestOptions["params"]) => {
    if (!params) return url;
    const hasQuery = url.includes("?");
    const prefix = hasQuery ? "&" : "?";
    const segments: string[] = [];
    for (const [key, val] of Object.entries(params)) {
        if (val !== undefined && val !== null) {
            segments.push(
                `${encodeURIComponent(key)}=${encodeURIComponent(String(val))}`,
            );
        }
    }
    return segments.length ? `${url}${prefix}${segments.join("&")}` : url;
};

const parseNon200Payload = (
    contentType: string | null,
    bodyText: string,
    status: number,
) => {
    const trimmed = bodyText.trim();
    if (
        contentType?.startsWith("application/json") ||
        trimmed.startsWith("{")
    ) {
        try {
            const parsed = JSON.parse(trimmed) as ApiResult<null>;
            if (parsed && typeof parsed === "object") {
                return {
                    data: parsed.data ?? null,
                    hasError: parsed.hasError ?? true,
                    errors:
                        Array.isArray(parsed.errors) && parsed.errors.length > 0
                            ? parsed.errors
                            : [trimmed || `HTTP ${status}`],
                };
            }
        } catch {
            // fall through
        }
    }
    return {
        data: null,
        hasError: true,
        errors: [bodyText || `HTTP ${status}`],
    };
};

export function getApiErrorMessage(
    error: unknown,
    fallback = "Đã có lỗi xảy ra. Vui lòng thử lại.",
): string {
    if (!error) return fallback;

    if (typeof error === "object") {
        const errObj = error as Record<string, unknown>;

        if (errObj.body && typeof errObj.body === "object") {
            const body = errObj.body as Record<string, unknown>;
            if (Array.isArray(body.errors) && body.errors.length > 0) {
                const first = body.errors[0];
                if (typeof first === "string" && first.trim()) {
                    if (first.trim().startsWith("{")) {
                        try {
                            const parsed = JSON.parse(first);
                            if (parsed?.errors?.[0])
                                return String(parsed.errors[0]);
                        } catch {
                            // ignore
                        }
                    }
                    return first;
                }
            }
        }

        if (errObj.response && typeof errObj.response === "object") {
            const resp = errObj.response as Record<string, unknown>;
            if (resp.data && typeof resp.data === "object") {
                const data = resp.data as Record<string, unknown>;
                if (Array.isArray(data.errors) && data.errors.length > 0) {
                    return String(data.errors[0]);
                }
            }
        }

        if (typeof errObj.message === "string" && errObj.message.trim()) {
            const msg = errObj.message.trim();
            if (msg.startsWith("{")) {
                try {
                    const parsed = JSON.parse(msg);
                    if (parsed?.errors?.[0]) return String(parsed.errors[0]);
                } catch {
                    // ignore
                }
            }
            return msg;
        }
    }

    if (typeof error === "string" && error.trim()) {
        return error.trim();
    }

    return fallback;
}

const prepareRequest = (
    method: string,
    path: string,
    body: unknown,
    options: RequestOptions,
    useAuth: boolean,
) => {
    const token = useAuth ? getAccessToken() : null;
    const url = buildURL(path, options.params);

    const headers: Record<string, string> = {
        ...options.headers,
    };

    if (token) {
        headers["Authorization"] = `Bearer ${token}`;
    }

    const isFormData = body instanceof FormData;
    if (
        !isFormData &&
        body !== undefined &&
        method !== "GET" &&
        method !== "HEAD"
    ) {
        headers["Content-Type"] = "application/json";
    }

    let bodyContent: string | FormData | undefined;
    if (body !== undefined && method !== "GET" && method !== "HEAD") {
        bodyContent = isFormData ? body : JSON.stringify(body);
    }

    return {
        method,
        path,
        url,
        headers,
        signal: options.signal,
        bodyContent,
    };
};

const executeRequest = async <T>(
    internals: RequestInternals,
    readResponse: (response: Response) => Promise<ApiResponse<T>> = parseResponse<T>,
) => {
    const fetchInit: RequestInit = {
        method: internals.method,
        headers: internals.headers,
        signal: internals.signal,
    };

    if (internals.bodyContent !== undefined) {
        fetchInit.body = internals.bodyContent;
    }

    const response = await fetch(internals.url, fetchInit);
    return readResponse(response);
};

const parseResponse = async <T>(response: Response) => {
    const status = response.status;

    if (response.ok) {
        const raw: ApiResult<T> = await response.json();
        if (raw.hasError) {
            throw new ApiError<ApiResult<T>>(
                raw.errors.join("; ") || "Unknown error",
                status,
                raw,
            );
        }
        return { data: raw.data, status, ok: true };
    }

    const contentType = response.headers.get("content-type");
    const bodyText = await response.text();
    const payload = parseNon200Payload(contentType, bodyText, status);

    throw new ApiError<ApiResult<null>>(
        payload.errors.join("; ") || `Request failed with status ${status}`,
        status,
        payload,
    );
};

export const publicApi = {
    get<T>(path: string, options?: RequestOptions): Promise<ApiResponse<T>> {
        const req = prepareRequest(
            "GET",
            path,
            undefined,
            options ?? {},
            false,
        );
        return executeRequest<T>(req);
    },

    post<T, B = Record<string, unknown>>(
        path: string,
        body?: B | FormData | null,
        options?: RequestOptions,
    ): Promise<ApiResponse<T>> {
        const req = prepareRequest("POST", path, body, options ?? {}, false);
        return executeRequest<T>(req);
    },

    put<T, B = Record<string, unknown>>(
        path: string,
        body?: B | FormData | null,
        options?: RequestOptions,
    ): Promise<ApiResponse<T>> {
        const req = prepareRequest("PUT", path, body, options ?? {}, false);
        return executeRequest<T>(req);
    },

    patch<T, B = Record<string, unknown>>(
        path: string,
        body?: B | FormData | null,
        options?: RequestOptions,
    ): Promise<ApiResponse<T>> {
        const req = prepareRequest("PATCH", path, body, options ?? {}, false);
        return executeRequest<T>(req);
    },

    delete<T>(path: string, options?: RequestOptions): Promise<ApiResponse<T>> {
        const req = prepareRequest(
            "DELETE",
            path,
            undefined,
            options ?? {},
            false,
        );
        return executeRequest<T>(req);
    },
};

export const privateApi = {
    download<B>(
        path: string,
        body: B,
        options?: RequestOptions,
    ): Promise<ApiResponse<Response>> {
        return privateRequest<Response, B>("POST", path, body, options ?? {}, async (response) => {
            if (!response.ok) await parseResponse<never>(response);
            return { data: response, status: response.status, ok: true };
        });
    },

    downloadGet(
        path: string,
        options?: RequestOptions,
    ): Promise<ApiResponse<Response>> {
        return privateRequest<Response>("GET", path, undefined, options ?? {}, async (response) => {
            if (!response.ok) await parseResponse<never>(response);
            return { data: response, status: response.status, ok: true };
        });
    },

    get<T>(path: string, options?: RequestOptions): Promise<ApiResponse<T>> {
        return privateRequest<T>("GET", path, undefined, options ?? {});
    },

    post<T, B = Record<string, unknown>>(
        path: string,
        body?: B | FormData | null,
        options?: RequestOptions,
    ): Promise<ApiResponse<T>> {
        return privateRequest<T, B>("POST", path, body, options ?? {});
    },

    put<T, B = Record<string, unknown>>(
        path: string,
        body?: B | FormData | null,
        options?: RequestOptions,
    ): Promise<ApiResponse<T>> {
        return privateRequest<T, B>("PUT", path, body, options ?? {});
    },

    patch<T, B = Record<string, unknown>>(
        path: string,
        body?: B | FormData | null,
        options?: RequestOptions,
    ): Promise<ApiResponse<T>> {
        return privateRequest<T, B>("PATCH", path, body, options ?? {});
    },

    delete<T>(path: string, options?: RequestOptions): Promise<ApiResponse<T>> {
        return privateRequest<T>("DELETE", path, undefined, options ?? {});
    },

    deleteWithBody<T, B = Record<string, unknown>>(
        path: string,
        body: B,
        options?: RequestOptions,
    ): Promise<ApiResponse<T>> {
        return privateRequest<T, B>("DELETE", path, body, options ?? {});
    },
};

const privateRequest = async <T, B = Record<string, unknown>>(
    method: string,
    path: string,
    body?: B | FormData | null,
    options: RequestOptions = {},
    readResponse: (response: Response) => Promise<ApiResponse<T>> = parseResponse<T>,
) => {
    const req = prepareRequest(method, path, body, options, true);

    try {
        return await executeRequest<T>(req, readResponse);
    } catch (error) {
        if (error instanceof ApiError && error.status === 401) {
            const refreshed = await ensureTokenRefresh();

            if (refreshed) {
                const newToken = getAccessToken();
                if (newToken) {
                    req.headers["Authorization"] = `Bearer ${newToken}`;
                }
                return executeRequest<T>(req, readResponse);
            }

            redirectToLogin();
            throw new ApiError<ApiResult<null>>(
                "Session expired – redirecting to login",
                401,
                { data: null, hasError: true, errors: ["Session expired"] },
            );
        }
        throw error;
    }
};

export const tokenStorage = {
    getAccessToken,
    getRefreshToken,
    persistTokens,
    clearTokens,
    refreshTokens: ensureTokenRefresh,
};
