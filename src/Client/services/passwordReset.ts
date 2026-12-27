import type { AccountIdentity, PasswordReset } from "@/libs/api";

export type PasswordResetMode = "link" | "code";

export function getPasswordStrength(password: string): { score: number; label: string; color: string } {
    if (!password) return { score: 0, label: "", color: "" };
    let score = 1;
    if (password.length >= 8) {
        score = 2;
        if (/[a-z]/.test(password) && /[A-Z]/.test(password)) score++;
        if (/\d/.test(password) || /[^A-Za-z0-9]/.test(password)) score++;
    }
    const levels = [
        { label: "Rất yếu", color: "#f43f5e" },
        { label: "Yếu", color: "#f97316" },
        { label: "Khá", color: "#eab308" },
        { label: "Mạnh", color: "#10b981" },
    ];
    return { score, ...levels[score - 1] };
}

export function createForgotPasswordPayload(email: string): AccountIdentity {
    return { email: email.trim() };
}

export function createResetPasswordPayload(input: {
    mode: PasswordResetMode;
    email: string;
    token: string;
    code: string;
    newPassword: string;
}): PasswordReset {
    return {
        email: input.email.trim(),
        token: input.mode === "link" ? input.token.trim() : "",
        code: input.mode === "code" ? input.code.trim() : "",
        newPassword: input.newPassword,
    };
}

