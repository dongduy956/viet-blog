import type { Metadata, Viewport } from "next";
import "./globals.css";
import AntdRegistry from "./AntdRegistry";
import { ThemeProvider } from "@/contexts/ThemeContext";
import { LanguageProvider } from "@/contexts/LanguageContext";
import { AssistantLauncher } from "@/components/public/assistant/AssistantLauncher";
import { SiteSettingsProvider } from "@/components/common/SiteSettingsProvider";
import { cdnImageLoader, cdnThumbnail, isCdnImage } from "@/libs/cdnImage";
import { resolveSiteSettings } from "@/services/siteSettings";
import { loadPublicSettings } from "@/services/siteSettings.server";
import { getSiteUrl } from "@/services/publicContent.server";

export const viewport: Viewport = {
  width: "device-width",
  initialScale: 1,
  maximumScale: 5,
};

export async function generateMetadata(): Promise<Metadata> {
  const site = resolveSiteSettings(await loadPublicSettings());
  const shareImage = site.shareImageUrl;
  return {
    metadataBase: new URL(getSiteUrl()),
    title: { default: site.defaultTitle, template: `%s | ${site.siteName}` },
    description: site.defaultDescription,
    icons: { icon: cdnThumbnail(site.faviconUrl) || "/favicon.ico" },
    openGraph: {
      type: "website",
      locale: "vi_VN",
      siteName: site.siteName,
      // Social networks skip images that are too heavy.
      images: isCdnImage(shareImage) ? cdnImageLoader({ src: shareImage, width: 1600 }) : shareImage || undefined,
    },
    twitter: { card: shareImage ? "summary_large_image" : "summary" },
    robots: site.indexingEnabled ? undefined : { index: false, follow: false },
  };
}

export default async function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  const settings = await loadPublicSettings();
  return (
    <html
      lang="vi"
      suppressHydrationWarning
      className="font-sans h-full antialiased"
    >
      <head>
        <link rel="alternate" type="application/rss+xml" title="RSS" href="/rss.xml" />
        <script
          dangerouslySetInnerHTML={{
            __html: `
              try {
                var theme = localStorage.getItem('devpulse_theme');
                var isDark = theme === 'dark' || ((!theme || theme === 'system') && window.matchMedia('(prefers-color-scheme: dark)').matches);
                if (isDark) {
                  document.documentElement.classList.add('dark');
                  document.documentElement.style.colorScheme = 'dark';
                } else {
                  document.documentElement.classList.remove('dark');
                  document.documentElement.style.colorScheme = 'light';
                }
              } catch (e) {}
            `,
          }}
        />
      </head>
      <body className="min-h-full overflow-x-hidden bg-[#fafaf9] text-slate-900 dark:bg-[#0c1015] dark:text-slate-100 transition-colors duration-200">
        <ThemeProvider>
          <LanguageProvider>
            <AntdRegistry>
              <SiteSettingsProvider settings={settings}>
                {children}
                <AssistantLauncher />
              </SiteSettingsProvider>
            </AntdRegistry>
          </LanguageProvider>
        </ThemeProvider>
      </body>
    </html>
  );
}
