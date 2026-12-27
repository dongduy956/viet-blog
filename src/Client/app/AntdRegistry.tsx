'use client';

import React from 'react';
import { createCache, extractStyle, StyleProvider } from '@ant-design/cssinjs';
import { useServerInsertedHTML } from 'next/navigation';
import { App, ConfigProvider, theme } from 'antd';
import viVN from 'antd/locale/vi_VN';
import enUS from 'antd/locale/en_US';
import { useTheme } from '@/contexts/ThemeContext';
import { useLanguage } from '@/contexts/LanguageContext';

export default function AntdRegistry({ children }: { children: React.ReactNode }) {
  const cache = React.useMemo(() => createCache(), []);
  const isServerInserted = React.useRef(false);
  const { isDark } = useTheme();
  const { locale } = useLanguage();

  useServerInsertedHTML(() => {
    if (isServerInserted.current) {
      return null;
    }
    isServerInserted.current = true;
    const styleText = extractStyle(cache);
    return (
      <style
        id="antd-cssinjs"
        dangerouslySetInnerHTML={{ __html: styleText }}
      />
    );
  });

  return (
    <StyleProvider cache={cache}>
      <ConfigProvider
        locale={locale === 'vi' ? viVN : enUS}
        theme={{
          algorithm: isDark ? theme.darkAlgorithm : theme.defaultAlgorithm,
          token: {
            colorPrimary: isDark ? '#2a6f63' : '#235c52',
            colorPrimaryHover: isDark ? '#358376' : '#1b4941',
            colorPrimaryActive: isDark ? '#20574d' : '#153933',
            borderRadius: 8,
            fontFamily: 'var(--font-sans)',
            ...(isDark
              ? {
                  colorBgLayout: '#0c1015',
                  colorBgContainer: '#131922',
                  colorBgElevated: '#17202c',
                  colorText: '#f8fafc',
                  colorTextSecondary: '#94a3b8',
                  colorBorder: '#1e2836',
                  colorBorderSecondary: '#1e2836',
                  colorLink: '#34d399',
                  colorLinkHover: '#6ee7b7',
                }
              : {
                  colorBgLayout: '#fafaf9',
                  colorBgContainer: '#ffffff',
                  colorBgElevated: '#ffffff',
                  colorText: '#0f172a',
                  colorTextSecondary: '#475569',
                  colorBorder: '#e6e9e7',
                  colorBorderSecondary: '#e6e9e7',
                  colorLink: '#235c52',
                  colorLinkHover: '#1b4941',
                }),
          },
          components: {
            Drawer: {
              colorBgElevated: isDark ? '#131922' : '#ffffff',
              colorSplit: isDark ? '#1e2836' : '#e6e9e7',
              footerPaddingBlock: 14,
              footerPaddingInline: 20,
            },
            Table: {
              colorBgContainer: isDark ? '#131922' : '#ffffff',
              headerBg: isDark ? '#18202b' : '#f4f6f5',
              headerColor: isDark ? '#94a3b8' : '#475569',
              headerSplitColor: 'transparent',
              borderColor: isDark ? '#1e2836' : '#e6e9e7',
              rowHoverBg: isDark ? '#18202b' : '#f4f6f5',
              rowSelectedBg: isDark ? 'rgba(42, 111, 99, 0.18)' : '#eef5f3',
              rowSelectedHoverBg: isDark ? 'rgba(42, 111, 99, 0.24)' : '#e2efeb',
            },
            Segmented: {
              trackBg: isDark ? '#18202b' : '#f4f6f5',
              itemSelectedBg: isDark ? '#131922' : '#ffffff',
              itemColor: isDark ? '#94a3b8' : '#475569',
              itemSelectedColor: isDark ? '#34d399' : '#235c52',
              itemHoverColor: isDark ? '#f8fafc' : '#0f172a',
              itemHoverBg: isDark ? 'rgba(255, 255, 255, 0.04)' : 'rgba(15, 23, 42, 0.04)',
            },
          },
        }}
      >
        <App>{children}</App>
      </ConfigProvider>
    </StyleProvider>
  );
}