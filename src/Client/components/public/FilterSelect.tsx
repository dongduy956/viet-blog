"use client";

import { Select } from "antd";
import { CheckOutlined, DownOutlined } from "@ant-design/icons";
import styles from "./FilterSelect.module.css";

interface FilterSelectProps {
  label: string;
  value: string;
  onChange: (value: string) => void;
  options: { label: string; value: string }[];
  className?: string;
}

export function FilterSelect({ label, value, onChange, options, className }: FilterSelectProps) {
  const items = value && !options.some(item => item.value === value)
    ? [{ label: value, value }, ...options]
    : options;

  return (
    <Select
      aria-label={label}
      value={value}
      options={items}
      onChange={onChange}
      className={`${styles.control} ${className ?? ""}`}
      classNames={{ popup: { root: styles.menu } }}
      suffixIcon={<DownOutlined aria-hidden className={styles.arrow} />}
      menuItemSelectedIcon={<CheckOutlined aria-hidden />}
      popupMatchSelectWidth={items.length > 5 ? 264 : 208}
      virtual={false}
      listHeight={288}
      placement="bottomRight"
    />
  );
}
