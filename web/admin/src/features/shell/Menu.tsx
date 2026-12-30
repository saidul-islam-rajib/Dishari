import { useEffect, useRef, useState } from "react";
import { NavLink, useMatch } from "react-router";
import { type MenuPage, menuGroups } from "@/features/pages.tsx";
import { usePermissions } from "@/shared/permissions.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button } from "@/shared/ui/basics.tsx";
import { Icon } from "@/shared/ui/Icon.tsx";
import type { IconName } from "@/shared/ui/icons.ts";
import { Brand, Side } from "@/shared/ui/layout.tsx";

const menuId = "menu";

export function useOpenPages(pages: MenuPage[]) {
  const permissions = usePermissions();
  const open = pages.filter((page) => permissions.data?.includes(page.permission));

  return menuGroups
    .map((group) => ({ group, pages: open.filter((page) => page.group === group) }))
    .filter((found) => found.pages.length > 0);
}

export function Menu({ pages }: { pages: MenuPage[] }) {
  const { write } = useTexts();
  const [isOpen, setIsOpen] = useState(false);
  const close = () => setIsOpen(false);

  return (
    <Side
      head={<Brand name={write("dashboard.title")} />}
      button={
        <Button
          look="menu"
          icon={isOpen ? "x" : "menu"}
          aria-expanded={isOpen}
          aria-controls={menuId}
          onClick={() => setIsOpen(!isOpen)}
        >
          {write("dashboard.menu")}
        </Button>
      }
    >
      <nav id={menuId} aria-label={write("dashboard.menu")} data-open={isOpen}>
        <ul>
          <Item to="/" icon="layout-dashboard" title={write("dashboard.home")} onOpen={close} />
        </ul>
        {useOpenPages(pages).map(({ group, pages: found }) => (
          <div key={group}>
            <h2>{write(`dashboard.menu.${group}`)}</h2>
            <ul aria-label={write(`dashboard.menu.${group}`)}>
              {found.map(({ path, icon, title }) => (
                <Item key={path} to={path} icon={icon} title={write(title)} onOpen={close} />
              ))}
            </ul>
          </div>
        ))}
      </nav>
    </Side>
  );
}

interface ItemProps {
  to: string;
  icon: IconName;
  title: string;
  onOpen: () => void;
}

function Item({ to, icon, title, onOpen }: ItemProps) {
  const item = useRef<HTMLLIElement>(null);
  const isHere = useMatch({ path: to, end: to === "/" }) !== null;

  useEffect(() => {
    if (isHere) {
      item.current?.scrollIntoView({ block: "nearest" });
    }
  }, [isHere]);

  return (
    <li ref={item}>
      <NavLink to={to} end={to === "/"} onClick={onOpen}>
        <Icon name={icon} size="small" />
        {title}
      </NavLink>
    </li>
  );
}
