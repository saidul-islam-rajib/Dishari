import { QueryClientProvider } from "@tanstack/react-query";
import { useState } from "react";
import { Route, Routes } from "react-router";
import { HomePage } from "@/features/home/HomePage.tsx";
import { FirstOwnerPage } from "@/features/join/FirstOwnerPage.tsx";
import { JoinPage } from "@/features/join/JoinPage.tsx";
import { StopContactPage } from "@/features/join/StopContactPage.tsx";
import { PretendPaymentPage } from "@/features/money/PretendPaymentPage.tsx";
import { type MenuPage, menuPages } from "@/features/pages.tsx";
import { Guarded, Stopped } from "@/features/shell/Guarded.tsx";
import { Shell } from "@/features/shell/Shell.tsx";
import { SignInPage } from "@/features/sign-in/SignInPage.tsx";
import { createQueries } from "@/shared/queries.ts";
import { startSession, useSession } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button } from "@/shared/ui/basics.tsx";
import { Alone } from "@/shared/ui/layout.tsx";
import { Loading, Stand } from "@/shared/ui/states.tsx";

export function App({ pages = menuPages }: { pages?: MenuPage[] }) {
  const [queries] = useState(createQueries);

  return (
    <QueryClientProvider client={queries}>
      <Routes>
        <Route path="/first-owner" element={<FirstOwnerPage />} />
        <Route path="/join" element={<JoinPage />} />
        <Route path="/stop-contact" element={<StopContactPage />} />
        <Route path="/pretend-payment/:number" element={<PretendPaymentPage />} />
        <Route path="*" element={<Inside pages={pages} />} />
      </Routes>
    </QueryClientProvider>
  );
}

function Inside({ pages }: { pages: MenuPage[] }) {
  const { write } = useTexts();
  const { stage } = useSession();

  if (stage === "starting") {
    return (
      <Alone>
        <Loading />
      </Alone>
    );
  }

  if (stage === "unreached") {
    return (
      <Alone>
        <Stand icon="wifi-off" title={write("dashboard.unreached")} help={write("dashboard.unreached_help")}>
          <Button icon="refresh-cw" onClick={() => startSession()}>
            {write("dashboard.try_again")}
          </Button>
        </Stand>
      </Alone>
    );
  }

  if (stage === "signedOut") {
    return <SignInPage />;
  }

  return (
    <Routes>
      <Route element={<Shell pages={pages} />}>
        <Route index element={<HomePage pages={pages} />} />
        {pages.map((page) => (
          <Route
            key={page.path}
            path={page.path}
            element={<Guarded permission={page.permission}>{page.content}</Guarded>}
          />
        ))}
        <Route
          path="*"
          element={
            <Stopped
              title="dashboard.unknown_page"
              help="dashboard.unknown_page_help"
              icon="file-question-mark"
            />
          }
        />
      </Route>
    </Routes>
  );
}
