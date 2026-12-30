import branding from "@config/branding.json";
import { useState } from "react";
import type { DangerType } from "@/features/map/dangers.ts";
import { type Fact, FactValue, useFacts } from "@/features/map/facts.tsx";
import { useIsAllowed } from "@/shared/permissions.ts";
import { callLive } from "@/shared/session.ts";
import { type TextKey, useTexts } from "@/shared/texts.ts";
import { Button, Notice } from "@/shared/ui/basics.tsx";
import { Field } from "@/shared/ui/form.tsx";
import { Facts, Fields, Help, OutsideLink, Toolbar } from "@/shared/ui/layout.tsx";
import { Media } from "@/shared/ui/Media.tsx";
import { Paper, PaperPart } from "@/shared/ui/Paper.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import {
  lettersKey,
  lettersPath,
  looksAfter,
  type RoadOffice,
  type SeriousHole,
  useMapLink,
  usePictures,
} from "./letters.ts";

const told: TextKey[] = [
  "dashboard.danger_type",
  "dashboard.last_confirmed",
  "dashboard.latitude",
  "dashboard.longitude",
  "dashboard.direction",
  "dashboard.road",
  "dashboard.height",
  "dashboard.depth_cm",
  "dashboard.width_cm",
  "dashboard.length_cm",
  "dashboard.sharp_edge",
];

interface LetterProps {
  holes: SeriousHole[];
  offices: RoadOffice[];
  types: DangerType[];
  onBack: () => void;
  onSent: () => void;
}

export function Letter({ holes, offices, types, onBack, onSent }: LetterProps) {
  const { write } = useTexts();
  const change = useChange(lettersKey);
  const canChange = useIsAllowed("dangers.change");
  const [id] = useState(() => crypto.randomUUID());
  const [office, setOffice] = useState(
    () => offices.find((one) => holes.some(({ road }) => looksAfter(one, road)))?.office ?? "",
  );
  const [opening, setOpening] = useState(() => write("dashboard.letter_opening_text"));
  const { canSee, pictures } = usePictures(holes.map(({ hole }) => hole.id));
  const chosen = offices.find((one) => one.office === office);
  const others = chosen ? holes.filter(({ road }) => !looksAfter(chosen, road)).length : 0;
  const before = holes.filter(({ lastLetter }) => lastLetter).length;
  const isReady = office.trim() !== "" && !pictures.some(({ isLoading }) => isLoading);
  const title = write("dashboard.letter_title", { count: holes.length });

  async function keep(reason: string) {
    await change(() =>
      callLive("POST", lettersPath, { id, office, holes: holes.map(({ hole }) => hole.id), reason }),
    );
    onSent();
  }

  return (
    <>
      <Toolbar
        end={
          <>
            <Button disabled={!isReady} onClick={() => window.print()}>
              {write("dashboard.letter_print")}
            </Button>
            {canChange && isReady && (
              <ReasonButton
                text="dashboard.letter_mark_sent"
                title={write("dashboard.letter_mark_sent")}
                help="dashboard.letter_mark_sent_help"
                send={keep}
              />
            )}
          </>
        }
      >
        <Button look="plain" onClick={onBack}>
          {write("dashboard.letter_back")}
        </Button>
      </Toolbar>
      {before > 0 && <Notice tone="warn">{write("dashboard.letter_sent_before", { count: before })}</Notice>}
      {others > 0 && <Notice tone="warn">{write("dashboard.letter_other_road", { count: others })}</Notice>}
      {!canSee && <Notice tone="warn">{write("dashboard.letter_no_right")}</Notice>}
      <Fields>
        <Field
          name="office"
          label={write("dashboard.letter_office")}
          help={write("dashboard.letter_office_help")}
          value={office}
          suggestions={offices.map((one) => one.office)}
          onChange={setOffice}
        />
        <Field
          name="opening"
          label={write("dashboard.letter_opening")}
          value={opening}
          isLong
          onChange={setOpening}
        />
      </Fields>
      <Paper title={title}>
        <p>{write("dashboard.letter_to", { office })}</p>
        <p>{write("dashboard.letter_from", { owner: branding.owner })}</p>
        <p>{opening}</p>
        {holes.map((hole, index) => (
          <HolePart
            key={hole.hole.id}
            hole={hole}
            number={index + 1}
            types={types}
            picture={canSee ? pictures[index] : undefined}
          />
        ))}
      </Paper>
    </>
  );
}

interface HolePartProps {
  hole: SeriousHole;
  number: number;
  types: DangerType[];
  picture: ReturnType<typeof usePictures>["pictures"][number] | undefined;
}

function HolePart({ hole: { hole, road }, number, types, picture }: HolePartProps) {
  const { write } = useTexts();
  const describe = useFacts(types);
  const link = useMapLink()(hole.details.place);
  const facts: Fact[] = describe(hole).filter(({ title, value }) => told.includes(title) && value);

  return (
    <PaperPart
      title={write("dashboard.letter_hole_named", {
        number,
        road: road ?? write("dashboard.letter_no_road"),
      })}
    >
      <Facts facts={facts.map((fact) => ({ title: fact.title, value: <FactValue {...fact} /> }))} />
      {link && <OutsideLink to={link}>{write("dashboard.letter_open_map")}</OutsideLink>}
      {picture && (
        <Loaded query={picture}>
          {(blob) =>
            blob ? (
              <Media blob={blob} isVideo={false} name={write("dashboard.letter_picture", { number })} />
            ) : (
              <Help>{write("dashboard.letter_no_picture")}</Help>
            )
          }
        </Loaded>
      )}
    </PaperPart>
  );
}
