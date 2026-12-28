import type { ReactNode } from "react";
import type { Permission } from "@/shared/permissions.ts";
import type { TextKey } from "@/shared/texts.ts";

export interface MenuPage {
  path: string;
  title: TextKey;
  help: TextKey;
  permission: Permission;
  content: ReactNode;
}

export const menuPages: MenuPage[] = [];
