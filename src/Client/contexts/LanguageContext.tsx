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

const LanguageContext = createContext<LanguageContextType | undefined>(
  undefined
);

export const LanguageProvider: React.FC<{ children: React.ReactNode }> = ({
  children,
}) => {
  const [locale, setLocaleState] = useState<Locale>("vi");
  useEffect(() => {
    const saved = localStorage.getItem(LANGUAGE_STORAGE_KEY) as Locale | null;
    if (saved === "vi" || saved === "en") {
      setLocaleState(saved);
      document.documentElement.lang = saved;
      i18n.changeLanguage(saved);
    } else {
      document.documentElement.lang = "vi";
      i18n.changeLanguage("vi");
    }
  }, []);

  const setLocale = useCallback((newLocale: Locale) => {
    setLocaleState(newLocale);
    document.documentElement.lang = newLocale;
    i18n.changeLanguage(newLocale);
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

  const t = useCallback(
    (key: string, options?: Record<string, unknown>) => {
      return i18n.t(key, options);
    },
    []
  );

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
