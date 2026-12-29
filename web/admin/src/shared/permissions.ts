import { useQuery } from "@tanstack/react-query";
import { read } from "./session.ts";

export type Permission = string;

export const usePermissions = () =>
  useQuery({
    queryKey: ["account", "permissions"],
    queryFn: () => read<Permission[]>("/account/permissions"),
  });

export function useIsAllowed(permission: Permission) {
  return usePermissions().data?.includes(permission) ?? false;
}
