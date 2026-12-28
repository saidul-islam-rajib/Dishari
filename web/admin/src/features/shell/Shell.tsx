import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { NavLink, Outlet } from "react-router";
import type { MenuPage } from "@/features/pages.tsx";
import { usePermissions } from "@/shared/permissions.ts";
import { read, signOut } from "@/shared/session.ts";
import { textSizes, useTextSize } from "@/shared/textSize.ts";
import { chooseLanguage, listLanguages, useTexts } from "@/shared/texts.ts";
import { Button, Loaded, Problems } from "@/shared/ui/basics.tsx";

interface OwnAccount {
  id: string;
  name: string;
}

export function Shell({ pages }: { pages: MenuPage[] }) {
  const { write, language } = useTexts();
  const permissions = usePermissions();
  const account = useQuery({ queryKey: ["account"], queryFn: () => read<OwnAccount>("/account") });
  const queries = useQueryClient();
  const languages = listLanguages();
  const [size, chooseSize] = useTextSize();

  const leaving = useMutation({ mutationFn: signOut, onSuccess: () => queries.clear() });

  return (
    <div className="shell">
      <a className="skip" href="#content">
        {write("dashboard.skip")}
      </a>
      <header className="top">
        <strong className="brand">{write("dashboard.title")}</strong>
        <span className="person">{account.data?.name}</span>
        {languages.length > 1 && (
          <select
            aria-label={write("dashboard.language")}
            value={language}
            onChange={(event) => chooseLanguage(event.target.value)}
          >
            {languages.map((choice) => (
              <option key={choice.code} value={choice.code}>
                {choice.name}
              </option>
            ))}
          </select>
        )}
        <select
          aria-label={write("dashboard.text_size")}
          value={size}
          onChange={(event) => chooseSize(event.target.value)}
        >
          {textSizes.map(({ scale, title }) => (
            <option key={scale} value={scale}>
              {write(title)}
            </option>
          ))}
        </select>
        <Button look="plain" isBusy={leaving.isPending} onClick={() => leaving.mutate()}>
          {write("dashboard.sign_out")}
        </Button>
      </header>
      <nav aria-label={write("dashboard.menu")}>
        <ul>
          <li>
            <NavLink to="/" end>
              {write("dashboard.home")}
            </NavLink>
          </li>
          {pages
            .filter((page) => permissions.data?.includes(page.permission))
            .map((page) => (
              <li key={page.path}>
                <NavLink to={page.path}>{write(page.title)}</NavLink>
              </li>
            ))}
        </ul>
      </nav>
      <main id="content" tabIndex={-1}>
        <Problems error={leaving.error} />
        <Loaded query={permissions}>{() => <Outlet />}</Loaded>
      </main>
    </div>
  );
}
