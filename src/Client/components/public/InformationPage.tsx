"use client";

import { useLanguage } from "@/contexts/LanguageContext";
import { useSiteSettings } from "@/services/settingsService";
import { PublicFooter } from "./PublicFooter";
import { PublicHeader } from "./PublicHeader";

interface InformationSection {
    title: string;
    paragraphs?: string[];
    items?: string[];
}

interface InformationContent {
    eyebrow: string;
    title: string;
    intro: string;
    updatedAt?: string;
    sections: InformationSection[];
}

interface InformationPageProps extends InformationContent {
    en?: InformationContent;
}

export function InformationPage({
    eyebrow,
    title,
    intro,
    updatedAt,
    sections,
    en,
}: InformationPageProps) {
    const { dict, locale } = useLanguage();
    const { siteName, contactEmail, securityEmail } = useSiteSettings();
    const active = locale === "en" && en ? en : { eyebrow, title, intro, updatedAt, sections };
    const formatText = (value: string) =>
        value
            .replaceAll("{siteName}", siteName)
            .replaceAll("{contactEmail}", contactEmail)
            .replaceAll("{securityEmail}", securityEmail);

    return (
        <div className="min-h-screen bg-[#fafaf9] dark:bg-[#0c1015] text-slate-900 dark:text-slate-100 transition-colors">
            <PublicHeader />
            <main className="mx-auto max-w-4xl px-4 py-10 sm:px-6">
                <article className="rounded-3xl border border-[#e6e9e7] bg-white p-6 shadow-sm sm:p-10 dark:border-[#1e2836] dark:bg-[#131922]">
                    <p className="text-xs font-bold uppercase tracking-[0.2em] text-[#235c52] dark:text-[#34d399]">
                        {formatText(active.eyebrow)}
                    </p>
                    <h1 className="mt-2 text-4xl font-black text-slate-950 dark:text-white">
                        {formatText(active.title)}
                    </h1>
                    <p className="mt-4 text-sm leading-7 text-slate-600 dark:text-slate-300">
                        {formatText(active.intro)}
                    </p>
                    {active.updatedAt ? (
                        <p className="mt-3 text-xs font-medium text-slate-400">
                            {dict.common.lastUpdated}: {active.updatedAt}
                        </p>
                    ) : null}

                    <div className="mt-9 space-y-8">
                        {active.sections.map((section) => (
                            <section key={section.title}>
                                <h2 className="text-xl font-black text-slate-950 dark:text-white">
                                    {formatText(section.title)}
                                </h2>
                                {section.paragraphs?.map((paragraph) => (
                                    <p
                                        key={paragraph}
                                        className="mt-3 text-sm leading-7 text-slate-600 dark:text-slate-300"
                                    >
                                        {formatText(paragraph)}
                                    </p>
                                ))}
                                {section.items ? (
                                    <ul className="mt-3 list-disc space-y-2 pl-5 text-sm leading-7 text-slate-600 dark:text-slate-300">
                                        {section.items.map((item) => (
                                            <li key={item}>{formatText(item)}</li>
                                        ))}
                                    </ul>
                                ) : null}
                            </section>
                        ))}
                    </div>
                </article>
            </main>
            <PublicFooter />
        </div>
    );
}
