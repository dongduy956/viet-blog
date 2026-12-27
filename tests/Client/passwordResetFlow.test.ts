import { describe, expect, test } from "bun:test";
import {
    createForgotPasswordPayload,
    createResetPasswordPayload,
} from "../../src/Client/services/passwordReset";
import { getApiErrorMessage } from "../../src/Client/libs/api/base";

describe("password reset payloads", () => {
    test("normalizes the forgot-password email", () => {
        expect(createForgotPasswordPayload("  admin@example.com ")).toEqual({
            email: "admin@example.com",
        });
    });

    test("link mode sends token and clears the one-time code", () => {
        expect(
            createResetPasswordPayload({
                mode: "link",
                email: " admin@example.com ",
                token: " token-value ",
                code: "123456",
                newPassword: "new-password",
            }),
        ).toEqual({
            email: "admin@example.com",
            token: "token-value",
            code: "",
            newPassword: "new-password",
        });
    });

    test("code mode sends the OTP and clears the email-link token", () => {
        expect(
            createResetPasswordPayload({
                mode: "code",
                email: " admin@example.com ",
                token: "token-value",
                code: " 123456 ",
                newPassword: "new-password",
            }),
        ).toEqual({
            email: "admin@example.com",
            token: "",
            code: "123456",
            newPassword: "new-password",
        });
    });
});

describe("getApiErrorMessage", () => {
    test("extracts error from body.errors array", () => {
        const error = {
            body: { errors: ["Email không tồn tại trong hệ thống."] },
        };
        expect(getApiErrorMessage(error)).toBe(
            "Email không tồn tại trong hệ thống.",
        );
    });

    test("extracts error when body.errors contains serialized json string", () => {
        const error = {
            body: { errors: ['{"errors":["Mã xác thực không hợp lệ."]}'] },
        };
        expect(getApiErrorMessage(error)).toBe("Mã xác thực không hợp lệ.");
    });

    test("extracts error from plain Error message", () => {
        const error = new Error("Mã hết hạn");
        expect(getApiErrorMessage(error)).toBe("Mã hết hạn");
    });

    test("returns fallback when error is undefined", () => {
        expect(getApiErrorMessage(undefined, "Lỗi mặc định")).toBe(
            "Lỗi mặc định",
        );
    });
});

