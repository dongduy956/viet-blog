import { describe, expect, spyOn, test } from "bun:test";
import { publicApi, tokenStorage } from "../../src/Client/libs/api";
import { createLoginPayload, login } from "../../src/Client/services/authService";

describe("login payload", () => {
    test("uses the API username field for email login without changing the password", () => {
        expect(createLoginPayload({ username: "  reader@example.com  ", password: " password with spaces " })).toEqual({
            username: "reader@example.com",
            password: " password with spaces ",
        });
    });

    test("keeps username casing for existing username logins", () => {
        expect(createLoginPayload({ username: "  Demo.Reader  ", password: "Password123!" })).toEqual({
            username: "Demo.Reader",
            password: "Password123!",
        });
    });

    test("preserves OTP mode and leading zeroes in the code", () => {
        expect(createLoginPayload({ username: " reader@example.com ", mode: "otp", code: "001234" })).toEqual({
            username: "reader@example.com",
            mode: "otp",
            code: "001234",
        });
    });
});

describe("login session", () => {
    test("persists the real API session after a successful login", async () => {
        const post = spyOn(publicApi, "post").mockResolvedValue({
            ok: true,
            status: 200,
            data: { accessToken: "api-access-token", refreshToken: "api-refresh-token", expiresIn: 900 },
        });
        const persistTokens = spyOn(tokenStorage, "persistTokens").mockImplementation(() => {});
        try {
            const result = await login({ username: " reader@example.com ", password: "Password123!" });
            expect(post).toHaveBeenCalledWith("/api/auth/login", { username: "reader@example.com", password: "Password123!" });
            expect(persistTokens).toHaveBeenCalledWith("api-access-token", "api-refresh-token", true);
            expect(result).toEqual({ accessToken: "api-access-token", refreshToken: "api-refresh-token" });
        } finally {
            post.mockRestore();
            persistTokens.mockRestore();
        }
    });

    test("does not persist a session when the API rejects the credentials", async () => {
        const failure = new Error("Invalid credentials");
        const post = spyOn(publicApi, "post").mockRejectedValue(failure);
        const persistTokens = spyOn(tokenStorage, "persistTokens").mockImplementation(() => {});
        try {
            await expect(login({ username: "reader@example.com", password: "wrong-password" })).rejects.toThrow("Invalid credentials");
            expect(persistTokens).not.toHaveBeenCalled();
        } finally {
            post.mockRestore();
            persistTokens.mockRestore();
        }
    });
});
