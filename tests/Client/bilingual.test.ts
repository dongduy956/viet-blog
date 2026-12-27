import { describe, expect, test } from "bun:test";
import { translations } from "../../src/Client/locales/dictionary";
import i18n from "../../src/Client/locales/i18n";
import viJson from "../../src/Client/locales/vi.json";
import enJson from "../../src/Client/locales/en.json";
import { getMenuItems } from "../../src/Client/app/admin/_layout/menuItems";
import type { AdminAccess } from "../../src/Client/app/admin/_layout/permissions";

describe("bilingual dictionary & menu localization", () => {
    test("vietnamese and english JSON files exist and have identical keys", () => {
        expect(viJson).toBeDefined();
        expect(enJson).toBeDefined();

        const viKeys = Object.keys(viJson).sort();
        const enKeys = Object.keys(enJson).sort();
        expect(viKeys).toEqual(enKeys);

        for (const section of viKeys as Array<keyof typeof viJson>) {
            const viSubKeys = Object.keys(viJson[section]).sort();
            const enSubKeys = Object.keys(enJson[section]).sort();
            expect(viSubKeys).toEqual(enSubKeys);
        }
    });

    test("dictionary values are non-empty strings", () => {
        for (const locale of ["vi", "en"] as const) {
            const dict = translations[locale];
            for (const section of Object.keys(dict) as Array<
                keyof typeof dict
            >) {
                const sub = dict[section];
                for (const [, val] of Object.entries(sub)) {
                    expect(typeof val).toBe("string");
                    expect((val as string).length).toBeGreaterThan(0);
                }
            }
        }
    });

    test("i18next library resolves translations correctly for vi and en", () => {
        expect(i18n.isInitialized).toBe(true);

        i18n.changeLanguage("vi");
        expect(i18n.t("common.save")).toBe("Lưu");
        expect(i18n.t("nav.home")).toBe("Trang chủ");
        expect(i18n.t("admin.dashboard")).toBe("Tổng quan");

        i18n.changeLanguage("en");
        expect(i18n.t("common.save")).toBe("Save");
        expect(i18n.t("nav.home")).toBe("Home");
        expect(i18n.t("admin.dashboard")).toBe("Dashboard");
    });

    test("getMenuItems localized for vi and en correctly", () => {
        const access: AdminAccess = {
            grantAllPermissions: true,
            permissionMasks: {},
        };

        const viMenu = getMenuItems(access, "vi");
        const enMenu = getMenuItems(access, "en");

        // Dashboard label
        const viDashboard = viMenu.find(
            (item) => item && "key" in item && item.key === "/admin",
        );
        const enDashboard = enMenu.find(
            (item) => item && "key" in item && item.key === "/admin",
        );

        expect(
            viDashboard && "label" in viDashboard ? viDashboard.label : "",
        ).toBe("Tổng quan");
        expect(
            enDashboard && "label" in enDashboard ? enDashboard.label : "",
        ).toBe("Dashboard");

        // Content group label
        const viContentGroup = viMenu.find(
            (item) => item && "key" in item && item.key === "content-group",
        );
        const enContentGroup = enMenu.find(
            (item) => item && "key" in item && item.key === "content-group",
        );

        expect(
            viContentGroup && "label" in viContentGroup
                ? viContentGroup.label
                : "",
        ).toBe("Quản Lý Nội Dung");
        expect(
            enContentGroup && "label" in enContentGroup
                ? enContentGroup.label
                : "",
        ).toBe("Content Management");
    });

    test("admin editorial workspace translation sections exist in both vi and en", () => {
        for (const dict of [viJson, enJson]) {
            expect(dict.admin.quickJump).toBeTruthy();
            expect(dict.admin.breadcrumbsRoot).toBeTruthy();
            expect(dict.adminPosts.title).toBeTruthy();
            expect(dict.adminPosts.newPost).toBeTruthy();
            expect(dict.adminPosts.unsavedChangesConfirm).toBeTruthy();
            expect(dict.adminComments.title).toBeTruthy();
            expect(dict.adminTaxonomy.categoriesTitle).toBeTruthy();
            expect(dict.adminMedia.title).toBeTruthy();
            expect(dict.adminUsers.title).toBeTruthy();
            expect(dict.adminRoles.title).toBeTruthy();
            expect(dict.adminAuth.loginTitle).toBeTruthy();
        }
    });
});

