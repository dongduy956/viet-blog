import { describe, expect, test } from "bun:test";
import { getLocalReturnUrl } from "../../src/Client/services/authService";

describe("getLocalReturnUrl", () => {
    test("keeps same-origin relative paths", () => {
        expect(getLocalReturnUrl("/admin/posts?page=2#draft", "/admin")).toBe(
            "/admin/posts?page=2#draft",
        );
    });

    test.each([
        "https://attacker.example/path",
        "//attacker.example/path",
        "\\\\attacker.example\\path",
        "/\\attacker.example/path",
        "/%2f%2fattacker.example/path",
        "/%5cattacker.example/path",
        "javascript:alert(1)",
        "admin/posts",
    ])("rejects unsafe redirect %s", (value) => {
        expect(getLocalReturnUrl(value, "/admin")).toBe("/admin");
    });
});
