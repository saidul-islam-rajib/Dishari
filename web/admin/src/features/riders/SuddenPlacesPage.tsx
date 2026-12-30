import { useMemo } from "react";
import { useDangerTexts } from "@/features/map/dangers.ts";
import { MapView } from "@/shared/map/MapView.tsx";
import { callEvidence, readEvidence } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { type Column, Moment, Page, Table } from "@/shared/ui/basics.tsx";
import { Paged, usePaged } from "@/shared/ui/paged.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { useChange } from "@/shared/useChange.ts";
import { type SuddenPlace, suddenKey, suddenPath } from "./riders.ts";

export function SuddenPlacesPage() {
  const { write } = useTexts();
  const places = usePaged<SuddenPlace>({
    queryKey: suddenKey,
    path: suddenPath,
    from: "after",
    idOf: ({ id }) => id,
    load: readEvidence,
  });

  return (
    <Page title={write("dashboard.sudden")} help={write("dashboard.sudden_help")}>
      <Paged query={places}>{(rows) => <PlaceList places={rows} />}</Paged>
    </Page>
  );
}

function PlaceList({ places }: { places: SuddenPlace[] }) {
  const { write } = useTexts();
  const { nameDirection, namePlace } = useDangerTexts();
  const change = useChange(suddenKey);
  const points = useMemo(
    () =>
      places.map(({ id, place }) => ({
        id,
        ...place,
        title: namePlace(place.latitude, place.longitude),
        look: "loud" as const,
      })),
    [places, namePlace],
  );
  const nameOf = ({ place }: SuddenPlace) => namePlace(place.latitude, place.longitude);
  const columns: Column<SuddenPlace>[] = [
    { title: "dashboard.place", show: nameOf },
    { title: "dashboard.direction", show: ({ direction }) => nameDirection(direction) },
    { title: "dashboard.sudden_riders", show: ({ riders }) => riders },
    { title: "dashboard.sudden_brakes", show: ({ brakes }) => brakes },
    { title: "dashboard.sudden_swerves", show: ({ swerves }) => swerves },
    { title: "dashboard.sudden_last", show: ({ lastHour }) => <Moment at={lastHour} /> },
    {
      title: "dashboard.actions",
      show: (place) => (
        <ReasonButton
          text="dashboard.sudden_close"
          title={write("dashboard.sudden_close_named", { name: nameOf(place) })}
          help="dashboard.sudden_close_help"
          send={(reason) =>
            change(() => callEvidence("POST", `${suddenPath}/close`, { id: place.id, reason }))
          }
        />
      ),
    },
  ];

  return (
    <>
      {points.length > 0 && <MapView points={points} />}
      <Table
        label={write("dashboard.sudden")}
        rows={places}
        columns={columns}
        keyOf={({ id }) => id}
        empty="dashboard.nothing_waits"
      />
    </>
  );
}
