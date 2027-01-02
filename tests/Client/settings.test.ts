import { describe, expect, test } from "bun:test";
import {
    DEFAULT_SITE_SETTINGS,
    resolveSiteSettings,
    type SettingItem,
} from "../../src/Client/services/settingsService";
import { changedSettings, isHttpUrl, settingsToForm } from "../../src/Client/libs/settingsForm";

// Like the Gateway, this leaves out a value that is empty.
const setting = (key: string, value: string): SettingItem => ({
    key,
    ...(value && { value }),
    valueType: "string",
    description: "",
    isPublic: true,
    updatedAt: "2026-10-02T00:00:00.000Z",
    updatedBy: 0,
});

describe("public site settings", () => {
    test("uses the moderation setting from the general settings page alongside Google sign-in", () => {
        const settings = resolveSiteSettings([
            setting("content.comments_require_approval", "true"),
            setting("content.comments_enabled", "false"),
            setting("auth.google_client_id", "example-client"),
        ]);
        expect(settings.commentApprovalRequired).toBe(true);
        expect(settings.commentsEnabled).toBe(false);
        expect(settings.googleClientId).toBe("example-client");
        expect(DEFAULT_SITE_SETTINGS.commentApprovalRequired).toBe(false);
    });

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

    test("falls back when a required setting is absent or blank", () => {
        expect(resolveSiteSettings([setting("site.name", "   ")])).toEqual(DEFAULT_SITE_SETTINGS);
        expect(DEFAULT_SITE_SETTINGS.siteName).toBe("App");
        expect(DEFAULT_SITE_SETTINGS.registrationEnabled).toBe(true);
    });

    test("keeps optional texts empty once they are saved empty", () => {
        const resolved = resolveSiteSettings([setting("site.tagline", ""), setting("site.description", "")]);

        expect(resolved.tagline).toBe("");
        expect(resolved.description).toBe("");
    });

    test("fills empty titles and addresses from the closest setting", () => {
        const resolved = resolveSiteSettings([
            setting("site.name", "Góc đọc"),
            setting("site.description", "Chuyện hay mỗi ngày"),
            setting("site.contact_email", "hello@example.com"),
            setting("site.editorial_email", ""),
            setting("seo.default_title", ""),
            setting("seo.default_description", ""),
        ]);

        expect(resolved.defaultTitle).toBe("Góc đọc");
        expect(resolved.defaultDescription).toBe("Chuyện hay mỗi ngày");
        expect(resolved.editorialEmail).toBe("hello@example.com");
        expect(resolved.securityEmail).toBe("hello@example.com");
    });

    test("reads switches and lists only the social pages that have an address", () => {
        const resolved = resolveSiteSettings([
            setting("content.registration_enabled", "false"),
            setting("seo.indexing_enabled", "False"),
            setting("social.youtube_url", "https://youtube.com/@goc-doc"),
            setting("social.facebook_url", ""),
        ]);

        expect(resolved.registrationEnabled).toBe(false);
        expect(resolved.indexingEnabled).toBe(false);
        expect(resolved.commentsEnabled).toBe(true);
        expect(resolved.socialLinks).toEqual([{ network: "youtube", url: "https://youtube.com/@goc-doc" }]);
    });

    test("rejects invalid or non-positive reading goals", () => {
        for (const value of ["", "invalid", "0", "-5", "Infinity"]) {
            expect(resolveSiteSettings([setting("reader.monthly_goal", value)]).monthlyReadingGoal)
                .toBe(DEFAULT_SITE_SETTINGS.monthlyReadingGoal);
        }
    });
});

describe("settings form", () => {
    const settings: SettingItem[] = [
        setting("site.name", "App"),
        { ...setting("content.comments_enabled", "true"), valueType: "boolean" },
        { ...setting("reader.monthly_goal", "24"), valueType: "number" },
        setting("site.tagline", "Learn every day"),
        setting("site.logo_url", ""),
        setting("internal.note", "not on the page"),
    ];

    test("sends only the values that were changed", () => {
        const values = settingsToForm(settings);
        expect(values).toMatchObject({ "content.comments_enabled": true, "reader.monthly_goal": 24 });
        expect(changedSettings(settings, { ...values, "site.name": " App " })).toEqual([]);

        expect(changedSettings(settings, {
            "site.name": "Góc đọc ", "content.comments_enabled": false, "reader.monthly_goal": 30,
        })).toEqual([
            { key: "site.name", value: "Góc đọc" },
            { key: "content.comments_enabled", value: "false" },
            { key: "reader.monthly_goal", value: "30" },
        ]);
    });

    test("clears a value, and does not count an empty one as changed", () => {
        const values = settingsToForm(settings);
        expect(values["site.logo_url"]).toBe("");
        expect(changedSettings(settings, { ...values, "site.logo_url": undefined, "site.tagline": "" }))
            .toEqual([{ key: "site.tagline", value: "" }]);
    });

    test("accepts only full web addresses for images and links", () => {
        expect(isHttpUrl("https://example.com/logo.png")).toBe(true);
        for (const value of ["", "example.com", "javascript:alert(1)", "/logo.png", "https://"]) {
            expect(isHttpUrl(value)).toBe(false);
        }
    });
});
