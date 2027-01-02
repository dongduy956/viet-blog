import type { AuthToken, TwoFactorSetup, TwoFactorStatus } from "@/libs/api";
import { privateApi, publicApi, tokenStorage, usePrivateApi } from "@/libs/api";
import { cleanCode } from "./authService";

const ACCOUNT_PATH = "/api/auth/me";

export function useTwoFactor(enabled = true) {
    return usePrivateApi<TwoFactorStatus>(enabled ? `${ACCOUNT_PATH}/two-factor` : null);
}

/** Every other device is signed out, so the answer carries new tokens for this one. */
export async function changePassword(currentPassword: string, newPassword: string) {
    const { data } = await privateApi.put<AuthToken>(`${ACCOUNT_PATH}/password`, { currentPassword, newPassword });
    tokenStorage.persistTokens(data.accessToken, data.refreshToken);
}

export async function beginTwoFactor(password: string) {
    return (await privateApi.post<TwoFactorSetup>(`${ACCOUNT_PATH}/two-factor`, { password })).data;
}

export async function enableTwoFactor(code: string) {
    const { data } = await privateApi.post<{ codes: string[] }>(
        `${ACCOUNT_PATH}/two-factor/enable`, { code: cleanCode(code) });
    return data.codes;
}

export async function disableTwoFactor(password: string) {
    await privateApi.post(`${ACCOUNT_PATH}/two-factor/disable`, { password });
}

export async function deleteAccount(password: string) {
    await privateApi.post(`${ACCOUNT_PATH}/delete`, { password });
    tokenStorage.clearTokens();
}

export async function resendEmailConfirmation() {
    await privateApi.post(`${ACCOUNT_PATH}/confirm-email`, {});
}

export async function confirmEmail(token: string) {
    await publicApi.post("/api/auth/confirm-email", { token });
}
