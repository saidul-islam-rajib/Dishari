import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Outlet, useLocation } from "react-router";
import { AlertBell } from "@/features/alerts/AlertBell.tsx";
import type { MenuPage } from "@/features/pages.tsx";
import { usePermissions } from "@/shared/permissions.ts";
import { read, signOut } from "@/shared/session.ts";
import { textSizes, useTextSize } from "@/shared/textSize.ts";
import { chooseLanguage, listLanguages, useTexts } from "@/shared/texts.ts";
import { Button, Problems } from "@/shared/ui/basics.tsx";
import { Frame, Person } from "@/shared/ui/layout.tsx";
import { Loaded, Safe } from "@/shared/ui/states.tsx";
import { Menu } from "./Menu.tsx";

interface OwnAccount {
  id: string;
  name: string;
}

export function Shell({ pages }: { pages: MenuPage[] }) {
  const { write, language } = useTexts();
  const permissions = usePermissions();
  const { pathname } = useLocation();
  const account = useQuery({ queryKey: ["account"], queryFn: () => read<OwnAccount>("/account") });
  const queries = useQueryClient();
  const languages = listLanguages();
  const [size, chooseSize] = useTextSize();

  const leaving = useMutation({ mutationFn: signOut, onSuccess: () => queries.clear() });

  return (
    <Frame
      skip={write("dashboard.skip")}
      menu={<Menu pages={pages} />}
      top={
        <>
          <Person name={account.data?.name} />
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
          <Button look="plain" icon="log-out" isBusy={leaving.isPending} onClick={() => leaving.mutate()}>
            {write("dashboard.sign_out")}
          </Button>
        </>
      }
    >
      <Problems error={leaving.error} />
      <AlertBell />
      <Loaded query={permissions}>
        {() => (
          <Safe place={pathname}>
            <Outlet />
          </Safe>
        )}
      </Loaded>
    </Frame>
  );
}
