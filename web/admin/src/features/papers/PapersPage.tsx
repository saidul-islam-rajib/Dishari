import { useState } from "react";
import { useTexts } from "@/shared/texts.ts";
import { Moment, Page } from "@/shared/ui/basics.tsx";
import { Chooser } from "@/shared/ui/form.tsx";
import { Card, Empty, PickRow, PlainList, Split } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { PersonCheck } from "./PersonCheck.tsx";
import { type CheckRow, usePaperNames, usePaperWords, useWaiting } from "./papers.ts";

const kinds = ["all", "riders", "customers"] as const;

export function PapersPage() {
  const { write } = useTexts();
  const waiting = useWaiting();
  const words = usePaperWords();
  const [openId, setOpenId] = useState<string>();

  return (
    <Page title={write("dashboard.papers")} help={write("dashboard.papers_help")}>
      <Split
        side={
          <Loaded query={waiting}>
            {(rows) => <Waiting rows={rows} openId={openId} onOpen={setOpenId} />}
          </Loaded>
        }
      >
        <Loaded query={words}>
          {(known) =>
            openId ? (
              <PersonCheck key={openId} accountId={openId} words={known} />
            ) : (
              <Empty>{write("dashboard.papers_choose")}</Empty>
            )
          }
        </Loaded>
      </Split>
    </Page>
  );
}

interface WaitingProps {
  rows: CheckRow[];
  openId: string | undefined;
  onOpen: (accountId: string) => void;
}

function Waiting({ rows, openId, onOpen }: WaitingProps) {
  const { write } = useTexts();
  const words = usePaperWords();
  const { nameVehicle } = usePaperNames(words.data);
  const [kind, setKind] = useState<string>("all");
  const shown = rows.filter(({ state }) => kind === "all" || (kind === "riders") === (state !== null));
  const describe = ({ state, vehicle, city, papers }: CheckRow) =>
    state === null
      ? write("dashboard.papers_customer")
      : write(state === "Waiting" ? "dashboard.papers_new_rider" : "dashboard.papers_known_rider", {
          vehicle: vehicle ? nameVehicle(vehicle) : "",
          city,
          count: papers,
        });

  return (
    <Card title={write("dashboard.papers_waiting", { count: rows.length })}>
      <Chooser
        label={write("dashboard.papers_show")}
        value={kind}
        choices={kinds.map((value) => ({ value, label: write(`dashboard.papers_show.${value}`) }))}
        onChoose={setKind}
      />
      {shown.length === 0 ? (
        <Empty>{write("dashboard.papers_none")}</Empty>
      ) : (
        <PlainList>
          {shown.map((row) => (
            <PickRow
              key={row.accountId}
              name={row.name}
              about={describe(row)}
              end={<Moment at={row.since} />}
              isPicked={row.accountId === openId}
              onPick={() => onOpen(row.accountId)}
            />
          ))}
        </PlainList>
      )}
    </Card>
  );
}
