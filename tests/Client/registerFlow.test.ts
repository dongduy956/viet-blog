import { describe, expect, test } from "bun:test";
import { createRegisterPayload } from "../../src/Client/services/authService";

describe("register payload", () => {
    test("normalizes identity fields without changing the password", () => {
        expect(createRegisterPayload({ email: "  User@Example.COM ", username: "  new-user ", displayName: "  Nguyễn Văn A  ", password: " password-with-spaces " })).toEqual({
            email: "user@example.com",
            username: "new-user",
            displayName: "Nguyễn Văn A",
            password: " password-with-spaces ",
        });
    });
    test("keeps avatar fields in the registration payload", () => {
        expect(createRegisterPayload({
            email: " user@example.com ", username: "user", displayName: "User", password: "password123",
            avatarFileContent: "data:image/png;base64,AQID", avatarFileName: "avatar.png", avatarMimeType: "image/png",
        })).toMatchObject({
            email: "user@example.com", avatarFileContent: "data:image/png;base64,AQID",
            avatarFileName: "avatar.png", avatarMimeType: "image/png",
        });
    });
});
