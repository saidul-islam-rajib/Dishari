import type { MenuPage } from "@/features/pages.tsx";
import { useOpenPages } from "@/features/shell/Menu.tsx";
import { useTexts } from "@/shared/texts.ts";
import { Page } from "@/shared/ui/basics.tsx";
import { Empty, Group, Tile, Tiles } from "@/shared/ui/layout.tsx";

export function HomePage({ pages }: { pages: MenuPage[] }) {
  const { write } = useTexts();
  const groups = useOpenPages(pages);

  return (
    <Page title={write("dashboard.home")}>
      {groups.length === 0 && <Empty>{write("dashboard.no_permissions")}</Empty>}
      {groups.map(({ group, pages: open }) => (
        <Group key={group} title={write(`dashboard.menu.${group}`)}>
          <Tiles>
            {open.map(({ path, icon, title, help }) => (
              <Tile key={path} to={path} icon={icon} title={write(title)} help={write(help)} />
            ))}
          </Tiles>
        </Group>
      ))}
    </Page>
  );
}
