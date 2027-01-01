import type { Metadata, Viewport } from "next";
import "./globals.css";
import AntdRegistry from "./AntdRegistry";
import { ThemeProvider } from "@/contexts/ThemeContext";
import { LanguageProvider } from "@/contexts/LanguageContext";
import { AssistantLauncher } from "@/components/public/assistant/AssistantLauncher";
import { loadPublicSiteSettings } from "@/services/siteSettings.server";

export const viewport: Viewport = {
  width: "device-width",
  initialScale: 1,
  maximumScale: 5,
};

export async function generateMetadata(): Promise<Metadata> {
  const { defaultTitle, defaultDescription } = await loadPublicSiteSettings();
  return {
    title: defaultTitle,
    description: defaultDescription,
  };
}

export default function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <html
      lang="vi"
      suppressHydrationWarning
      className="font-sans h-full antialiased"
    >
      <head>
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
              {children}
              <AssistantLauncher />
            </AntdRegistry>
          </LanguageProvider>
        </ThemeProvider>
      </body>
    </html>
  );
}
