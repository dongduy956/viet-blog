"use client";

import React, {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
} from "react";
import { I18nextProvider } from "react-i18next";
import { useHydrated } from "@/hooks/useHydrated";
import i18n from "@/locales/i18n";
import {
  Locale,
  TranslationDictionary,
  translations,
} from "@/locales/dictionary";

interface LanguageContextType {
  locale: Locale;
  dict: TranslationDictionary;
  t: (key: string, options?: Record<string, unknown>) => string;
  setLocale: (locale: Locale) => void;
  toggleLocale: () => void;
}

const LANGUAGE_STORAGE_KEY = "devpulse_lang";

function readStoredLocale(): Locale {
  try {
    return localStorage.getItem(LANGUAGE_STORAGE_KEY) === "en" ? "en" : "vi";
  } catch {
    return "vi";
  }
}

const LanguageContext = createContext<LanguageContextType | undefined>(
  undefined
);

export const LanguageProvider: React.FC<{ children: React.ReactNode }> = ({
  children,
}) => {
  const hydrated = useHydrated();
  const storedLocale = useMemo<Locale>(
    () => (hydrated ? readStoredLocale() : "vi"),
    [hydrated]
  );
  const [selectedLocale, setSelectedLocale] = useState<Locale | null>(null);
  const locale = selectedLocale ?? storedLocale;

  useEffect(() => {
    document.documentElement.lang = locale;
    i18n.changeLanguage(locale);
  }, [locale]);

  const setLocale = useCallback((newLocale: Locale) => {
    setSelectedLocale(newLocale);
    try {
      localStorage.setItem(LANGUAGE_STORAGE_KEY, newLocale);
    } catch {
      // Ignore localStorage errors
    }
  }, []);

  const toggleLocale = useCallback(() => {
    const next: Locale = locale === "vi" ? "en" : "vi";
    setLocale(next);
  }, [locale, setLocale]);

  const dict = useMemo(() => {
    return translations[locale];
  }, [locale]);

  // Bound to the locale being rendered: i18n itself only switches after the commit.
  const t = useMemo(() => {
    const translate = i18n.getFixedT(locale);
    return (key: string, options?: Record<string, unknown>) =>
      translate(key, options);
  }, [locale]);

  const value = useMemo(
    () => ({
      locale,
      dict,
      t,
      setLocale,
      toggleLocale,
    }),
    [locale, dict, t, setLocale, toggleLocale]
  );

  return (
    <I18nextProvider i18n={i18n}>
      <LanguageContext.Provider value={value}>
        {children}
      </LanguageContext.Provider>
    </I18nextProvider>
  );
};

export const useLanguage = (): LanguageContextType => {
  const context = useContext(LanguageContext);
  if (!context) {
    throw new Error("useLanguage must be used within a LanguageProvider");
  }
  return context;
};
