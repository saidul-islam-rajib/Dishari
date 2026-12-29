import { useQuery } from "@tanstack/react-query";
import { read } from "@/shared/session.ts";

export interface Role {
  id: string;
  name: string;
  permissions: string[];
  isOwner: boolean;
  people: number;
  version: number;
}

export interface RoleList {
  roles: Role[];
  permissions: string[];
}

export const rolesKey = ["roles"];
export const useRoles = (enabled = true) =>
  useQuery({ queryKey: rolesKey, queryFn: () => read<RoleList>("/admin/roles"), enabled });
