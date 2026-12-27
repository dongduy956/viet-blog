import { useState } from "react";
import Image from "next/image";
import { FolderOutlined, ReadOutlined, TagOutlined } from "@ant-design/icons";
import type { TaxonomyKind } from "../_layout/taxonomy";
import styles from "./taxonomy.module.css";

export const icons = {
  categories: <FolderOutlined />,
  tags: <TagOutlined />,
  series: <ReadOutlined />,
};

export function TaxonomyIcon({ kind, url }: { kind: TaxonomyKind; url?: string }) {
  const [failed, setFailed] = useState<string>();
  return (
    <span className={styles.icon} data-kind={kind} aria-hidden="true">
      {url && url !== failed ? (
        <Image
          src={url}
          alt=""
          fill
          sizes="64px"
          unoptimized
          className="object-cover"
          onError={() => setFailed(url)}
        />
      ) : icons[kind]}
    </span>
  );
}
