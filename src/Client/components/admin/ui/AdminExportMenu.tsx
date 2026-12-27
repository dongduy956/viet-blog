"use client";

import { Button, Dropdown, Space, Tooltip } from "antd";
import { DownloadOutlined, DownOutlined, FileExcelOutlined, FileTextOutlined } from "@ant-design/icons";
import { useLanguage } from "@/contexts/LanguageContext";
import type { ExportFormat } from "@/services/exportJobs";

interface AdminExportMenuProps {
  loading: boolean;
  onExport: (format: ExportFormat) => void;
}

export function AdminExportMenu({ loading, onExport }: AdminExportMenuProps) {
  const { locale } = useLanguage();
  const vi = locale === "vi";
  const excel = vi ? "Xuất Excel" : "Export Excel";
  const formats = vi ? "Chọn định dạng xuất" : "Choose export format";
  return (
    <Space.Compact className="admin-export">
      <Tooltip title={vi ? "Tệp sẽ tự tải xuống khi xử lý xong." : "The file downloads when ready."}>
        <Button icon={<DownloadOutlined />} onClick={() => onExport("xlsx")} loading={loading} aria-label={excel}>
          <span className="hidden sm:inline">{loading ? (vi ? "Đang tạo…" : "Preparing…") : excel}</span>
          <span className="sm:hidden">{vi ? "Xuất" : "Export"}</span>
        </Button>
      </Tooltip>
      <Dropdown
        disabled={loading}
        trigger={["click"]}
        placement="bottomRight"
        menu={{
          items: [
            { key: "xlsx", icon: <FileExcelOutlined />, label: excel + " (.xlsx)" },
            { key: "csv", icon: <FileTextOutlined />, label: vi ? "Xuất CSV (.csv)" : "Export CSV (.csv)" },
          ],
          onClick: ({ key }) => onExport(key === "csv" ? "csv" : "xlsx"),
        }}
      >
        <Button aria-label={formats} title={formats} icon={<DownOutlined className="text-xs" />} disabled={loading} />
      </Dropdown>
    </Space.Compact>
  );
}
