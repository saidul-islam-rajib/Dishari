import { useState } from "react";
import { callEvidence, readEvidence } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Moment, Page } from "@/shared/ui/basics.tsx";
import { Card, Empty, Help } from "@/shared/ui/layout.tsx";
import { Paged, usePaged } from "@/shared/ui/paged.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import { Marker } from "./Marker.tsx";
import {
  cantTell,
  type Disagreement,
  disagreementsKey,
  type Marking,
  type MarkingChoices,
  trainingPath,
  useMarkingChoices,
} from "./marking.ts";

export function DisagreementsPage() {
  const { write } = useTexts();
  const choices = useMarkingChoices();
  const disagreements = usePaged<Disagreement>({
    queryKey: disagreementsKey,
    path: `${trainingPath}/disagreements`,
    from: "after",
    idOf: ({ picture }) => picture.id,
    load: readEvidence,
  });
  const [open, setOpen] = useState<string>();

  return (
    <Page title={write("dashboard.disagreements")} help={write("dashboard.disagreements_help")}>
      <Paged query={disagreements}>
        {(rows) =>
          rows.length === 0 ? (
            <Empty>{write("dashboard.nothing_waits")}</Empty>
          ) : (
            rows.map((row, index) => (
              <Card
                key={row.picture.id}
                title={write("dashboard.disagreement_number", { number: index + 1 })}
              >
                <Help>
                  <Moment at={row.picture.takenAt} />
                </Help>
                {open === row.picture.id ? (
                  <Loaded query={choices}>{(known) => <Settle row={row} choices={known} />}</Loaded>
                ) : (
                  <Button look="plain" onClick={() => setOpen(row.picture.id)}>
                    {write("dashboard.decide_marks")}
                  </Button>
                )}
              </Card>
            ))
          )
        }
      </Paged>
    </Page>
  );
}

function Settle({ row, choices }: { row: Disagreement; choices: MarkingChoices }) {
  const { write } = useTexts();
  const change = useChange(disagreementsKey);
  const [shown, setShown] = useState<"first" | "second">("first");
  const other = shown === "first" ? "second" : "first";

  const send = (marking: Marking) => (reason: string) =>
    change(() => callEvidence("POST", `${trainingPath}/settle`, { ...marking, id: row.picture.id, reason }));

  return (
    <>
      <Help role="status">
        {write(shown === "first" ? "dashboard.first_marks" : "dashboard.second_marks")}{" "}
        {row[shown].answer === "CantTell" && write("dashboard.marked_cant_tell")}
      </Help>
      <Marker
        key={shown}
        file={`disagreements/${row.picture.id}`}
        choices={choices}
        start={row[shown]}
        actions={(marking) => (
          <>
            <ReasonButton
              text="dashboard.save_marks"
              title={write("dashboard.save_marks")}
              send={(reason) => send(marking)(reason)}
            />
            <ReasonButton
              text="dashboard.cant_tell"
              title={write("dashboard.cant_tell")}
              send={(reason) => send(cantTell)(reason)}
            />
            <Button look="plain" onClick={() => setShown(other)}>
              {write(other === "first" ? "dashboard.show_first" : "dashboard.show_second")}
            </Button>
          </>
        )}
      />
    </>
  );
}
