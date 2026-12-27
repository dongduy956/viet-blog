import { describe, expect, test } from "bun:test";
import {
    DEFAULT_SITE_SETTINGS,
    resolveSiteSettings,
    type SettingItem,
} from "../../src/Client/services/settingsService";

const setting = (key: string, value: string): SettingItem => ({
    key,
    value,
    valueType: "string",
    description: "",
    isPublic: true,
    updatedAt: "2026-10-02T00:00:00.000Z",
    updatedBy: 0,
});

describe("public site settings", () => {
    test("uses public values returned by the API", () => {
        const resolved = resolveSiteSettings([
            setting("site.name", "Knowledge Hub"),
            setting("site.contact_email", "hello@example.com"),
            setting("site.editorial_email", "editors@example.com"),
            setting("site.security_email", "security@example.com"),
            setting("reader.monthly_goal", "40"),
            setting("site.tagline", "Learn every day"),
            setting("seo.default_title", "Knowledge Hub SEO"),
            setting("seo.default_description", "Knowledge for everyone"),
        ]);

        expect(resolved.siteName).toBe("Knowledge Hub");
        expect(resolved.contactEmail).toBe("hello@example.com");
        expect(resolved.editorialEmail).toBe("editors@example.com");
        expect(resolved.securityEmail).toBe("security@example.com");
        expect(resolved.monthlyReadingGoal).toBe(40);
        expect(resolved.tagline).toBe("Learn every day");
        expect(resolved.defaultTitle).toBe("Knowledge Hub SEO");
        expect(resolved.defaultDescription).toBe("Knowledge for everyone");
        expect(resolved.description).toBe(DEFAULT_SITE_SETTINGS.description);
    });

    test("falls back when a setting is absent or blank", () => {
        const resolved = resolveSiteSettings([setting("site.name", "   ")]);

        expect(resolved).toEqual(DEFAULT_SITE_SETTINGS);
    });

    test("rejects invalid or non-positive reading goals", () => {
        for (const value of ["", "invalid", "0", "-5", "Infinity"]) {
            expect(resolveSiteSettings([setting("reader.monthly_goal", value)]).monthlyReadingGoal)
                .toBe(DEFAULT_SITE_SETTINGS.monthlyReadingGoal);
        }
    });
});
