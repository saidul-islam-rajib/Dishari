import { useState } from "react";
import { Link } from "react-router";
import { type DangerType, useDangerTexts, useDangerTypes } from "@/features/map/dangers.ts";
import { addValues } from "@/shared/api.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, type Column, Loaded, Moment, Page, Table } from "@/shared/ui/basics.tsx";
import { Tick } from "@/shared/ui/form.tsx";
import { Badge, Group, Help, Toolbar } from "@/shared/ui/layout.tsx";
import { Paged } from "@/shared/ui/paged.tsx";
import { Letter } from "./Letter.tsx";
import {
  looksAfter,
  type RoadLetter,
  type RoadOffice,
  type SeriousHole,
  useLetters,
  useRoadOffices,
  useSeriousHoles,
} from "./letters.ts";

export function LettersPage() {
  const { write } = useTexts();
  const types = useDangerTypes();
  const offices = useRoadOffices();
  const [picked, setPicked] = useState<SeriousHole[]>([]);
  const [isWriting, setIsWriting] = useState(false);

  function finish() {
    setPicked([]);
    setIsWriting(false);
  }

  return (
    <Page title={write("dashboard.letters")} help={write("dashboard.letters_help")}>
      <Loaded query={types}>
        {(known) => (
          <Loaded query={offices}>
            {(list) =>
              isWriting ? (
                <Letter
                  holes={picked}
                  offices={list}
                  types={known}
                  onBack={() => setIsWriting(false)}
                  onSent={finish}
                />
              ) : (
                <>
                  <Holes
                    types={known}
                    offices={list}
                    picked={picked}
                    onPick={setPicked}
                    onWrite={() => setIsWriting(true)}
                  />
                  <SentLetters />
                </>
              )
            }
          </Loaded>
        )}
      </Loaded>
    </Page>
  );
}

interface HolesProps {
  types: DangerType[];
  offices: RoadOffice[];
  picked: SeriousHole[];
  onPick: (holes: SeriousHole[]) => void;
  onWrite: () => void;
}

function Holes({ types, offices, picked, onPick, onWrite }: HolesProps) {
  const { write } = useTexts();
  const { nameDanger } = useDangerTexts(types);
  const holes = useSeriousHoles();
  const isPicked = ({ hole }: SeriousHole) => picked.some((other) => other.hole.id === hole.id);
  const nameHole = ({ hole: { details } }: SeriousHole) =>
    nameDanger(details.type, details.place.latitude, details.place.longitude);

  const columns: Column<SeriousHole>[] = [
    {
      title: "dashboard.letter_in",
      show: (row) => (
        <Tick
          label={write("dashboard.letter_pick", { name: nameHole(row) })}
          isChecked={isPicked(row)}
          onChange={() =>
            onPick(isPicked(row) ? picked.filter((other) => other.hole.id !== row.hole.id) : [...picked, row])
          }
        />
      ),
    },
    {
      title: "dashboard.road",
      show: ({ hole, road }) => (
        <Link to={addValues("/map", { danger: hole.id })}>{road ?? write("dashboard.letter_no_road")}</Link>
      ),
    },
    { title: "dashboard.depth_cm", show: ({ hole }) => hole.details.size?.depthCm },
    { title: "dashboard.letter_office", show: ({ road }) => <OfficeOf offices={offices} road={road} /> },
    { title: "dashboard.letter_last", show: ({ lastLetter }) => <LastLetter letter={lastLetter} /> },
  ];

  return (
    <Group title={write("dashboard.letter_holes")}>
      <Paged query={holes}>
        {(rows) => (
          <Table
            rows={rows}
            columns={columns}
            keyOf={({ hole }) => hole.id}
            empty="dashboard.letter_no_holes"
          />
        )}
      </Paged>
      {picked.length > 0 && (
        <Toolbar end={<Button onClick={onWrite}>{write("dashboard.letter_write")}</Button>}>
          <Help role="status">{write("dashboard.letter_picked", { count: picked.length })}</Help>
        </Toolbar>
      )}
    </Group>
  );
}

function OfficeOf({ offices, road }: { offices: RoadOffice[]; road: string | null }) {
  const { write } = useTexts();
  const found = offices.filter((office) => looksAfter(office, road));

  return found.length > 0 ? (
    found.map(({ office }) => office).join(", ")
  ) : (
    <Badge tone="warn">{write("dashboard.letter_no_office")}</Badge>
  );
}

function LastLetter({ letter }: { letter: RoadLetter | null }) {
  const { write } = useTexts();

  return letter ? (
    <>
      <Moment at={letter.sentAt} />
      <Help>{write("dashboard.letter_sent_to", { office: letter.office })}</Help>
    </>
  ) : (
    write("dashboard.letter_never")
  );
}

const sentColumns: Column<RoadLetter>[] = [
  { title: "dashboard.when", show: ({ sentAt }) => <Moment at={sentAt} /> },
  { title: "dashboard.letter_office", show: ({ office }) => office },
  { title: "dashboard.letter_count", show: ({ holes }) => holes.length },
];

function SentLetters() {
  const { write } = useTexts();

  return (
    <Group title={write("dashboard.letters_sent")}>
      <Paged query={useLetters()}>
        {(rows) => (
          <Table rows={rows} columns={sentColumns} keyOf={({ id }) => id} empty="dashboard.letters_none" />
        )}
      </Paged>
    </Group>
  );
}
