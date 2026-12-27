import i18n from "i18next";
import { initReactI18next } from "react-i18next";
import viJson from "./vi.json";
import enJson from "./en.json";

export const defaultNS = "translation";
export const resources = {
    vi: { translation: viJson },
    en: { translation: enJson },
} as const;

if (!i18n.isInitialized) {
    i18n.use(initReactI18next).init({
        resources,
        lng: "vi",
        fallbackLng: "vi",
        ns: ["translation"],
        defaultNS: "translation",
        interpolation: {
            escapeValue: false,
        },
        react: {
            useSuspense: false,
        },
    });
}

export default i18n;

