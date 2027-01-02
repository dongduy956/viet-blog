import type {
    LoginCredential,
    AuthToken,
    LoginOtpTarget,
    LoginOtpChallenge,
} from "@/libs/api";
import {
    ApiError,
    privateApi,
    publicApi,
    tokenStorage,
    usePrivateMutation,
    usePublicMutation,
} from "@/libs/api";
import type { Registration, RegisteredUser } from "@/libs/api";
import type {
    AccountIdentity,
    ForgotChallenge,
    PasswordReset,
    PasswordResetChallenge,
} from "@/libs/api";

export interface LoginResult {
    accessToken: string;
    refreshToken: string;
    /** When set nobody is signed in yet: the person still has to enter a code. */
    twoFactorTicket?: string;
}

/** Keeps the tokens, unless the account asks for a second step. */
export function finishLogin(data: AuthToken, remember = true): LoginResult {
    if (data.twoFactorTicket)
        return { accessToken: "", refreshToken: "", twoFactorTicket: data.twoFactorTicket };
    tokenStorage.persistTokens(data.accessToken, data.refreshToken, remember);
    return { accessToken: data.accessToken, refreshToken: data.refreshToken };
}

/** People type codes with spaces or dashes. */
export function cleanCode(value: string) {
    return value.replace(/[\s-]/g, "");
}

export function enterTwoFactorCode(ticket: string, code: string, remember = true): Promise<LoginResult> {
    return login({ username: "", mode: "two_factor", twoFactorTicket: ticket, code: cleanCode(code) }, remember);
}

export async function loginWithGoogle(idToken: string, remember = true): Promise<LoginResult> {
    const response = await publicApi.post<AuthToken>("/api/auth/google", { idToken });
    return finishLogin(response.data, remember);
}

export function getLocalReturnUrl(value: string | null, fallback: string): string {
    if (!value || !value.startsWith("/") || value.startsWith("//")) return fallback;
    try {
        const decoded = decodeURIComponent(value);
        if (/[\\\u0000-\u0020\u007f]/.test(decoded) || decoded.startsWith("//")) return fallback;
        const base = "https://local.invalid";
        const target = new URL(value, base);
        return target.origin === base ? `${target.pathname}${target.search}${target.hash}` : fallback;
    } catch {
        return fallback;
    }
}

export function createLoginPayload(payload: LoginCredential): LoginCredential {
    return { ...payload, username: payload.username.trim() };
}

export function useLogin() {
    const mutation = usePublicMutation<AuthToken>("/api/auth/login", "POST");

    const login = async (payload: LoginCredential, remember = true): Promise<LoginResult> => {
        return finishLogin(await mutation.trigger(createLoginPayload(payload)), remember);
    };

    return { login, ...mutation };
}

export function useRequestLoginOtp() {
    const mutation = usePublicMutation<LoginOtpChallenge>(
        "/api/auth/login-otp",
        "POST",
    );
    return {
        requestLoginOtp: (payload: LoginOtpTarget) => mutation.trigger(payload),
        ...mutation,
    };
}

export function createRegisterPayload(payload: Registration): Registration {
    if (payload.password.length < 8) throw new Error("Mật khẩu cần ít nhất 8 ký tự / Password must contain at least 8 characters");
    return {
        ...payload,
        email: payload.email.trim().toLowerCase(),
        username: payload.username.trim(),
        displayName: payload.displayName.trim(),
    };
}

export function useRegister() {
    const mutation = usePublicMutation<RegisteredUser>(
        "/api/auth/register",
        "POST",
    );
    return {
        register: (payload: Registration) =>
            mutation.trigger(createRegisterPayload(payload)),
        ...mutation,
    };
}

export function useForgotPassword() {
    const mutation = usePublicMutation<ForgotChallenge>(
        "/api/auth/forgot-password",
        "POST",
    );

    const forgotPassword = async (payload: AccountIdentity): Promise<ForgotChallenge> => {
        try {
            await mutation.trigger(payload);
        } catch (error) {
            if (!(error instanceof ApiError) || error.status !== 404) throw error;
        }
        return { accepted: true };
    };
    return { forgotPassword, ...mutation };
}

export function useResetPassword() {
    const mutation = usePublicMutation<PasswordResetChallenge>(
        "/api/auth/reset-password",
        "POST",
    );

    const resetPassword = (payload: PasswordReset) => mutation.trigger(payload);
    return { resetPassword, ...mutation };
}

/** Hook: đăng xuất, gọi revoke + clear token */
export function useLogout() {
    const mutation = usePrivateMutation("/api/auth/logout", "POST");

    const logout = async (): Promise<void> => {
        const refreshToken = tokenStorage.getRefreshToken();
        if (refreshToken) {
            try {
                await mutation.trigger({ refreshToken });
            } catch {
                // Revoke thất bại vẫn clear local
            }
        }
        tokenStorage.clearTokens();
    };

    return { logout, ...mutation };
}

export async function login(payload: LoginCredential, remember = true): Promise<LoginResult> {
    const res = await publicApi.post<AuthToken>("/api/auth/login", {
        ...createLoginPayload(payload),
    });
    return finishLogin(res.data, remember);
}

export async function logout(): Promise<void> {
    const refreshToken = tokenStorage.getRefreshToken();
    if (refreshToken) {
        try {
            await privateApi.post("/api/auth/logout", { refreshToken });
        } catch {
            // Revoke thất bại vẫn clear
        }
    }
    tokenStorage.clearTokens();
}

export const authService = { login, logout };

