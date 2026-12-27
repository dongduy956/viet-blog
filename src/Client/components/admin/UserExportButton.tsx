"use client";

import { useState } from "react";
import { App } from "antd";
import { AdminExportMenu } from "./ui/AdminExportMenu";
import { useLanguage } from "@/contexts/LanguageContext";
import { getApiErrorMessage } from "@/libs/api";
import { type ExportFormat } from "@/services/exportJobs";
import {
    createUserExport,
    trackUserExportJob,
    type UserExportFilters,
} from "@/services/userExport";

export function UserExportButton({ filters }: { filters: UserExportFilters }) {
    const { message } = App.useApp();
    const { locale } = useLanguage();
    const english = locale === "en";
    const [submitting, setSubmitting] = useState(false);

    const handleExport = async (format: ExportFormat) => {
        if (submitting) return;
        setSubmitting(true);
        try {
            const job = await createUserExport(filters, format);
            trackUserExportJob(job);
            message.success(english
                ? "User export started. You can navigate or reload the page."
                : "Đã bắt đầu xuất người dùng. Bạn có thể chuyển trang hoặc tải lại trang.");
        } catch (error) {
            message.error(getApiErrorMessage(error, english
                ? "Unable to start user export. Please retry."
                : "Không thể bắt đầu xuất người dùng. Vui lòng thử lại."));
        } finally {
            setSubmitting(false);
        }
    };

    return <AdminExportMenu loading={submitting} onExport={handleExport} />;
}
