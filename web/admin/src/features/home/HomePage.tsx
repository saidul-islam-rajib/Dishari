import { Link } from "react-router";
import type { MenuPage } from "@/features/pages.tsx";
import { usePermissions } from "@/shared/permissions.ts";
import { useTexts } from "@/shared/texts.ts";
import { Page } from "@/shared/ui/basics.tsx";
import { Tiles } from "@/shared/ui/layout.tsx";

export function HomePage({ pages }: { pages: MenuPage[] }) {
  const { write } = useTexts();
  const { data: permissions = [] } = usePermissions();
  const open = pages.filter((page) => permissions.includes(page.permission));

  return (
    <Page title={write("dashboard.home")}>
      {permissions.length === 0 ? (
        <p>{write("dashboard.no_permissions")}</p>
      ) : (
        <Tiles>
          {open.map((page) => (
            <li key={page.path}>
              <Link to={page.path}>{write(page.title)}</Link>
              <p>{write(page.help)}</p>
            </li>
          ))}
        </Tiles>
      )}
    </Page>
  );
}
