"use client";

import React, { Suspense } from "react";
import { ErrorStatusPage } from "@/components/common/ErrorStatusPage";
import { Spin } from "antd";

export default function GlobalNotFound() {
  return (
    <Suspense
      fallback={
        <div className="min-h-screen flex items-center justify-center bg-[#f8fafc]">
          <Spin size="large" />
        </div>
      }
    >
      <ErrorStatusPage statusCode={404} />
    </Suspense>
  );
}

