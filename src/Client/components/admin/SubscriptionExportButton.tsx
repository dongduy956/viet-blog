"use client";

import { useState } from "react";
import { AdminExportMenu } from "./ui/AdminExportMenu";
import { App } from "antd";
import { getApiErrorMessage } from "@/libs/api";
import { useLanguage } from "@/contexts/LanguageContext";
import { type ExportFormat } from "@/services/exportJobs";
import {
    createSubscriptionExport,
    trackSubscriptionExportJob,
    type SubscriptionExportFilters,
    type SubscriptionExportKind,
} from "@/services/subscriptionExport";

interface SubscriptionExportButtonProps {
    kind: SubscriptionExportKind;
    filters: SubscriptionExportFilters;
}

export function SubscriptionExportButton({
    kind,
    filters,
}: SubscriptionExportButtonProps) {
    const { message } = App.useApp();
    const { locale } = useLanguage();
    const english = locale === "en";
    const [submitting, setSubmitting] = useState(false);

    const handleExport = async (format: ExportFormat) => {
        if (submitting) return;
        setSubmitting(true);
        try {
            const job = await createSubscriptionExport(kind, filters, format);
            trackSubscriptionExportJob(job);
            message.success(english
                ? "Subscriber export started. You can navigate or reload the page."
                : "Đã bắt đầu xuất danh sách đăng ký. Bạn có thể chuyển trang hoặc tải lại trang.");
        } catch (error) {
            message.error(getApiErrorMessage(
                error,
                english
                    ? "Unable to start the subscriber export. Please retry."
                    : "Không thể bắt đầu xuất danh sách đăng ký. Vui lòng thử lại.",
            ));
        } finally {
            setSubmitting(false);
        }
    };

    return <AdminExportMenu loading={submitting} onExport={handleExport} />;
}
