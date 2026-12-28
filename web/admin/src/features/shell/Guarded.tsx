import type { ReactNode } from "react";
import { Link } from "react-router";
import { type Permission, useIsAllowed } from "@/shared/permissions.ts";
import { type TextKey, useTexts } from "@/shared/texts.ts";
import { Page } from "@/shared/ui/basics.tsx";

export function Guarded({ permission, children }: { permission: Permission; children: ReactNode }) {
  return useIsAllowed(permission) ? (
    children
  ) : (
    <Stopped title="dashboard.closed_page" help="dashboard.closed_page_help" />
  );
}

export function Stopped({ title, help }: { title: TextKey; help: TextKey }) {
  const { write } = useTexts();

  return (
    <Page title={write(title)}>
      <p>{write(help)}</p>
      <Link to="/">{write("dashboard.home")}</Link>
    </Page>
  );
}
