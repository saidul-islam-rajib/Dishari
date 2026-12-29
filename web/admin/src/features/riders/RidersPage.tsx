import { useSearchParams } from "react-router";
import { readEvidence } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Page } from "@/shared/ui/basics.tsx";
import { Paged, usePaged } from "@/shared/ui/paged.tsx";
import { RiderDetails } from "./RiderDetails.tsx";
import { RiderTable } from "./RiderTable.tsx";
import { type Rider, ridersKey, ridersPath } from "./riders.ts";
import { StepReviews } from "./StepReviews.tsx";
import { StoppedViewers } from "./StoppedViewers.tsx";

export function RidersPage() {
  const [address] = useSearchParams();
  const id = address.get("rider");
  return id ? <RiderDetails key={id} id={id} /> : <Riders />;
}

function Riders() {
  const { write } = useTexts();
  const riders = usePaged<Rider>({
    queryKey: [...ridersKey, "list"],
    path: ridersPath,
    from: "before",
    idOf: ({ accountId }) => accountId,
    load: readEvidence,
  });

  return (
    <Page title={write("dashboard.riders")}>
      <p className="help">{write("dashboard.riders_help")}</p>
      <StepReviews />
      <StoppedViewers />
      <h2>{write("dashboard.riders_noticed")}</h2>
      <Paged query={riders}>
        {(rows) => (
          <RiderTable label={write("dashboard.riders_noticed")} riders={rows} empty="dashboard.riders_none" />
        )}
      </Paged>
    </Page>
  );
}
