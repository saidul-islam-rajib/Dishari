import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { useIsAllowed } from "@/shared/permissions.ts";
import { readEvidence } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button } from "@/shared/ui/basics.tsx";
import { Actions } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { RiderTable } from "./RiderTable.tsx";
import { manageRiders, type Rider, ridersKey } from "./riders.ts";

export function Reporters({ report }: { report: string }) {
  const { write } = useTexts();
  const mayManage = useIsAllowed(manageRiders);
  const [isOpen, setIsOpen] = useState(false);

  if (!mayManage) {
    return null;
  }

  return isOpen ? (
    <ReporterList report={report} />
  ) : (
    <Actions>
      <Button look="plain" onClick={() => setIsOpen(true)}>
        {write("dashboard.show_reporters")}
      </Button>
    </Actions>
  );
}

function ReporterList({ report }: { report: string }) {
  const { write } = useTexts();
  const riders = useQuery({
    queryKey: [...ridersKey, "of", report],
    queryFn: () => readEvidence<Rider[]>(`/admin/reports/${report}/riders`),
  });

  return (
    <Loaded query={riders}>
      {(rows) => (
        <RiderTable label={write("dashboard.riders")} riders={rows} empty="dashboard.reporters_gone" />
      )}
    </Loaded>
  );
}
