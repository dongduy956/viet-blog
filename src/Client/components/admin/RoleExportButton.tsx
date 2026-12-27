"use client";

import { useState } from "react";
import { App } from "antd";
import { AdminExportMenu } from "./ui/AdminExportMenu";
import { getApiErrorMessage } from "@/libs/api";
import { useLanguage } from "@/contexts/LanguageContext";
import {
    createRoleExport,
    trackRoleExportJob,
    type RoleExportFilters,
    type ExportFormat,
} from "@/services/roleExport";

export function RoleExportButton({ filters }: { filters: RoleExportFilters }) {
    const { message } = App.useApp();
    const { locale } = useLanguage();
    const english = locale === "en";
    const [submitting, setSubmitting] = useState(false);

    const handleExport = async (format: ExportFormat) => {
        if (submitting) return;
        setSubmitting(true);
        try {
            const job = await createRoleExport(filters, format);
            trackRoleExportJob(job);
            message.success(english
                ? "Export started. You can navigate or reload the page."
                : "Đã bắt đầu xuất dữ liệu. Bạn có thể chuyển trang hoặc tải lại trang.");
        } catch (error) {
            message.error(getApiErrorMessage(error, english
                ? "Unable to start the export. Please retry."
                : "Không thể bắt đầu xuất dữ liệu. Vui lòng thử lại."));
        } finally {
            setSubmitting(false);
        }
    };

    return <AdminExportMenu loading={submitting} onExport={handleExport} />;
}
