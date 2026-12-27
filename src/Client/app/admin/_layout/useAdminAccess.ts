"use client";

import { tokenStorage } from "@/libs/api";
import { useState } from "react";
import { parseAdminAccessToken, type AdminAccess } from "./permissions";

export function useCurrentAdminAccess() {
  const [access] = useState<AdminAccess | null>(() => {
    const token = tokenStorage.getAccessToken();
    return token ? parseAdminAccessToken(token) : null;
  });

  return access;
}
