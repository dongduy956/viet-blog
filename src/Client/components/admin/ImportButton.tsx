"use client";

import { useRef, useState } from "react";
import { App, Button, Modal, Tooltip } from "antd";
import { CloudUploadOutlined, DownloadOutlined, FileExcelOutlined, UploadOutlined } from "@ant-design/icons";
import { getApiErrorMessage } from "@/libs/api";
import { useLanguage } from "@/contexts/LanguageContext";
import { ACTION_BITS, hasPermission } from "@/app/admin/_layout/permissions";
import { useCurrentAdminAccess } from "@/app/admin/_layout/useAdminAccess";
import {
    downloadImportTemplate,
    startImport,
    trackImportJob,
    type ImportFormat,
    type ImportResource,
} from "@/services/importJobs";

interface ImportButtonProps {
    resourceType: ImportResource;
    resourceLabel: string;
}

export function ImportButton({ resourceType, resourceLabel }: ImportButtonProps) {
    const { message } = App.useApp();
    const { locale } = useLanguage();
    const access = useCurrentAdminAccess();
    const english = locale === "en";
    const canWrite = hasPermission(access, resourceType, ACTION_BITS.create) &&
        hasPermission(access, resourceType, ACTION_BITS.update);
    const inputRef = useRef<HTMLInputElement>(null);
    const [open, setOpen] = useState(false);
    const [file, setFile] = useState<File | null>(null);
    const [submitting, setSubmitting] = useState(false);
    const [downloading, setDownloading] = useState<ImportFormat | null>(null);

    const chooseFile = (nextFile: File | null) => {
        if (submitting || !nextFile) return;
        if (!/\.(csv|xlsx)$/i.test(nextFile.name)) {
            message.error(english ? "Choose a CSV or XLSX file." : "Vui lòng chọn tệp CSV hoặc XLSX.");
            if (inputRef.current) inputRef.current.value = "";
            return;
        }
        setFile(nextFile);
    };

    const close = () => {
        if (submitting) return;
        setOpen(false);
        setFile(null);
        if (inputRef.current) inputRef.current.value = "";
    };

    const submit = async () => {
        if (!file || submitting) return;
        setSubmitting(true);
        try {
            const job = await startImport(resourceType, file);
            trackImportJob(job);
            message.success(english
                ? `Importing ${resourceLabel} in the background.`
                : `Đã bắt đầu nhập ${resourceLabel} ở chế độ nền.`);
            setOpen(false);
            setFile(null);
            if (inputRef.current) inputRef.current.value = "";
        } catch (error) {
            message.error(getApiErrorMessage(error, english
                ? "Unable to start the import. Please retry."
                : "Không thể bắt đầu nhập dữ liệu. Vui lòng thử lại."));
        } finally {
            setSubmitting(false);
        }
    };

    const downloadTemplate = async (format: ImportFormat) => {
        if (downloading) return;
        setDownloading(format);
        try {
            await downloadImportTemplate(resourceType, format);
        } catch (error) {
            message.error(getApiErrorMessage(error, english
                ? "Unable to download the template."
                : "Không thể tải file mẫu."));
        } finally {
            setDownloading(null);
        }
    };

    if (!canWrite) return null;

    return (
        <>
            <Tooltip title={english
                ? "Uploads a CSV/XLSX file and processes it smoothly in the background."
                : "Tải lên tệp CSV/XLSX để nhập dữ liệu tự động ở chế độ nền."}>
                <Button
                    icon={<UploadOutlined />}
                    aria-label={english ? "Import" : "Nhập dữ liệu"}
                    onClick={() => setOpen(true)}
                    className="!min-h-[44px] sm:!min-h-[36px] sm:!h-9 !rounded-lg !border-[var(--border-subtle)] !text-xs !font-medium !text-[var(--foreground)] !bg-[var(--surface-card)] hover:!bg-[var(--surface-muted)]"
                >
                    <span className="hidden sm:inline">{english ? "Import" : "Nhập dữ liệu"}</span>
                    <span className="sm:hidden">{english ? "Import" : "Nhập"}</span>
                </Button>
            </Tooltip>

            <Modal
                rootClassName="admin-dialog"
                centered
                width={540}
                title={english ? `Import ${resourceLabel}` : `Nhập ${resourceLabel}`}
                open={open}
                onCancel={close}
                onOk={() => void submit()}
                okText={english ? "Start import" : "Bắt đầu nhập"}
                cancelText={english ? "Cancel" : "Hủy"}
                confirmLoading={submitting}
                okButtonProps={{ disabled: !file }}
                destroyOnHidden
            >
                <div className="space-y-4">
                    <p className="text-sm leading-relaxed text-text-secondary">
                        {english
                            ? "Use the latest template. Valid rows will be imported and any errors will be available in a downloadable report."
                            : "Dùng mẫu mới nhất để nhập dữ liệu. Các dòng hợp lệ sẽ được nhập. Bạn có thể tải báo cáo để kiểm tra những dòng có lỗi."}
                    </p>
                    <div className="grid grid-cols-2 gap-2">
                        {(["csv", "xlsx"] as const).map(format => (
                            <Button
                                key={format}
                                icon={<DownloadOutlined />}
                                loading={downloading === format}
                                disabled={submitting || Boolean(downloading && downloading !== format)}
                                onClick={() => void downloadTemplate(format)}
                            >
                                {format === "csv"
                                    ? (english ? "CSV template" : "Mẫu CSV")
                                    : (english ? "Excel template" : "Mẫu Excel")}
                            </Button>
                        ))}
                    </div>
                    <label
                        className="relative flex cursor-pointer flex-col items-center gap-2 rounded-xl border border-dashed border-primary/40 bg-(--primary-light) px-4 py-6 text-center transition-colors hover:border-primary focus-within:ring-2 focus-within:ring-primary-ink"
                        onDragOver={event => event.preventDefault()}
                        onDrop={event => {
                            event.preventDefault();
                            chooseFile(event.dataTransfer.files[0] ?? null);
                        }}
                    >
                        <input
                            ref={inputRef}
                            type="file"
                            disabled={submitting}
                            accept=".csv,.xlsx,text/csv,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
                            onChange={event => chooseFile(event.target.files?.[0] ?? null)}
                            className="sr-only"
                            aria-label={english ? "Import file" : "Tệp cần nhập"}
                        />
                        <span className="text-3xl text-primary-ink">
                            {file ? <FileExcelOutlined /> : <CloudUploadOutlined />}
                        </span>
                        <span className="max-w-full text-sm font-semibold wrap-anywhere text-foreground" aria-live="polite">
                            {file?.name ?? (english ? "Choose a file or drop it here" : "Chọn tệp hoặc kéo thả vào đây")}
                        </span>
                        <span className="text-xs text-text-secondary">
                            {file
                                ? `${(file.size / 1024).toLocaleString(locale, { maximumFractionDigits: 1 })} KB · ${english ? "Choose another file" : "Chọn tệp khác"}`
                                : "CSV · XLSX"}
                        </span>
                    </label>
                </div>
            </Modal>
        </>
    );
}
