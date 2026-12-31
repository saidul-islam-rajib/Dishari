import type { ReactNode } from "react";
import { type Permission, useIsAllowed } from "@/shared/permissions.ts";
import { type TextKey, useTexts } from "@/shared/texts.ts";
import { Page } from "@/shared/ui/basics.tsx";
import type { IconName } from "@/shared/ui/icons.ts";
import { ButtonLink } from "@/shared/ui/layout.tsx";
import { Stand } from "@/shared/ui/states.tsx";

export function Guarded({ permission, children }: { permission: Permission; children: ReactNode }) {
  return useIsAllowed(permission) ? (
    children
  ) : (
    <Stopped title="dashboard.closed_page" help="dashboard.closed_page_help" icon="lock" />
  );
}

export function Stopped({ title, help, icon }: { title: TextKey; help: TextKey; icon: IconName }) {
  const { write } = useTexts();

  return (
    <Page title={write(title)}>
      <Stand icon={icon} help={write(help)}>
        <ButtonLink to="/">{write("dashboard.home")}</ButtonLink>
      </Stand>
    </Page>
  );
}
