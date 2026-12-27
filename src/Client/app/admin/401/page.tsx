"use client";

import React, { Suspense } from "react";
import { ErrorStatusPage } from "@/components/common/ErrorStatusPage";
import { Spin } from "antd";

export default function AdminPage401() {
  return (
    <Suspense
      fallback={
        <div className="min-h-screen flex items-center justify-center bg-[#fafaf9] dark:bg-[#0c1015]">
          <Spin size="large" />
        </div>
      }
    >
      <ErrorStatusPage statusCode={401} isAdmin />
    </Suspense>
  );
}
