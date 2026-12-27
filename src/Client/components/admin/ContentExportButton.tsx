"use client";

import { useState } from "react";
import { App } from "antd";
import { AdminExportMenu } from "./ui/AdminExportMenu";
import { getApiErrorMessage } from "@/libs/api";
import { useLanguage } from "@/contexts/LanguageContext";
import { trackExportJob, type ExportFormat, type ExportJob } from "@/services/exportJobs";

interface ContentExportButtonProps {
    resourceLabel: string;
    createExport: (format: ExportFormat) => Promise<ExportJob>;
}

export function ContentExportButton({ resourceLabel, createExport }: ContentExportButtonProps) {
    const { message } = App.useApp();
    const { locale } = useLanguage();
    const english = locale === "en";
    const [submitting, setSubmitting] = useState(false);

    const handleExport = async (format: ExportFormat) => {
        if (submitting) return;
        setSubmitting(true);
        try {
            trackExportJob(await createExport(format));
            message.success(english
                ? `${resourceLabel} export started. You can navigate or reload the page.`
                : `Đã bắt đầu xuất ${resourceLabel}. Bạn có thể chuyển trang hoặc tải lại trang.`);
        } catch (error) {
            message.error(getApiErrorMessage(error, english
                ? `Unable to start the ${resourceLabel} export. Please retry.`
                : `Không thể bắt đầu xuất ${resourceLabel}. Vui lòng thử lại.`));
        } finally {
            setSubmitting(false);
        }
    };

    return <AdminExportMenu loading={submitting} onExport={handleExport} />;
}
