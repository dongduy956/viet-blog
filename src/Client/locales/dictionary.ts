import viJson from "./vi.json";
import enJson from "./en.json";

export type Locale = "vi" | "en";

export const translations = {
    vi: viJson,
    en: enJson,
} as const;

type DeepString<T> = {
    [K in keyof T]: T[K] extends string
        ? string
        : T[K] extends object
          ? DeepString<T[K]>
          : T[K];
};

export type TranslationDictionary = DeepString<typeof viJson>;

