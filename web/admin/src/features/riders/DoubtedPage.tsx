import { Link } from "react-router";
import { type KnownType, useDangerTexts, useKnownTypes } from "@/features/map/dangers.ts";
import { reviewsPath } from "@/features/reviews/reviews.ts";
import { addValues } from "@/shared/api.ts";
import { useIsAllowed } from "@/shared/permissions.ts";
import { callEvidence, readEvidence } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { type Column, Moment, Page, Table } from "@/shared/ui/basics.tsx";
import { Actions } from "@/shared/ui/layout.tsx";
import { Paged, usePaged } from "@/shared/ui/paged.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import { type DoubtedHole, doubtedKey } from "./riders.ts";

const path = `${reviewsPath}/doubted`;

export function DoubtedPage() {
  const { write } = useTexts();
  const types = useKnownTypes();

  return (
    <Page title={write("dashboard.doubted")} help={write("dashboard.doubted_help")}>
      <Loaded query={types}>{(known) => <Doubted types={known} />}</Loaded>
    </Page>
  );
}

function Doubted({ types }: { types: KnownType[] }) {
  const { write } = useTexts();
  const { nameDanger } = useDangerTexts(types);
  const canSeeMap = useIsAllowed("dangers.view");
  const change = useChange(doubtedKey);
  const holes = usePaged<DoubtedHole>({
    queryKey: doubtedKey,
    path,
    from: "after",
    idOf: ({ id }) => id,
    load: readEvidence,
  });
  const nameOf = ({ type, place }: DoubtedHole) => nameDanger(type, place.latitude, place.longitude);
  const columns: Column<DoubtedHole>[] = [
    {
      title: "dashboard.danger_type",
      show: (hole) =>
        canSeeMap ? <Link to={addValues("/map", { danger: hole.id })}>{nameOf(hole)}</Link> : nameOf(hole),
    },
    { title: "dashboard.riders_who_reported", show: ({ riders }) => riders },
    { title: "dashboard.riders_not_blocked", show: ({ otherRiders }) => otherRiders },
    { title: "dashboard.doubted_since", show: ({ doubtedAt }) => <Moment at={doubtedAt} /> },
    {
      title: "dashboard.actions",
      show: (hole) =>
        hole.mayDecide ? (
          <Actions>
            <ReasonButton
              text="dashboard.keep_hole"
              title={write("dashboard.keep_hole_named", { name: nameOf(hole) })}
              help="dashboard.keep_hole_help"
              send={(reason) => change(() => callEvidence("POST", `${path}/keep`, { id: hole.id, reason }))}
            />
            <ReasonButton
              text="dashboard.take_back_hole"
              title={write("dashboard.take_back_hole_named", { name: nameOf(hole) })}
              help="dashboard.undo_decision_help"
              isDangerous
              send={(reason) =>
                change(() =>
                  callEvidence("POST", `${reviewsPath}/undo`, { id: hole.id, number: hole.number, reason }),
                )
              }
            />
          </Actions>
        ) : (
          write("reviews.own_report")
        ),
    },
  ];

  return (
    <Paged query={holes}>
      {(rows) => (
        <Table
          label={write("dashboard.doubted")}
          rows={rows}
          columns={columns}
          keyOf={({ id }) => id}
          empty="dashboard.nothing_waits"
        />
      )}
    </Paged>
  );
}
