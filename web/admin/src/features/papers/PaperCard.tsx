import { useState } from "react";
import { useTexts } from "@/shared/texts.ts";
import { Button, Dialog, Problems, showDay } from "@/shared/ui/basics.tsx";
import { Field, Form, type FormValues } from "@/shared/ui/form.tsx";
import { Icon } from "@/shared/ui/Icon.tsx";
import { paperIcon } from "@/shared/ui/icons.ts";
import { Actions, Badge, Card, Facts, Gallery, Help, type ShownFact } from "@/shared/ui/layout.tsx";
import { Media } from "@/shared/ui/Media.tsx";
import type { Decide } from "./PersonCheck.tsx";
import {
  openPicture,
  type PaperSide,
  type PaperWords,
  papersPath,
  stateTones,
  type TeamPaper,
  usePaperNames,
} from "./papers.ts";

interface PaperCardProps {
  paper: TeamPaper;
  plate: string | undefined;
  words: PaperWords;
  decide: Decide;
}

interface OpenedPicture {
  side: PaperSide;
  blob: Blob;
}

export function PaperCard({ paper, plate, words, decide }: PaperCardProps) {
  const { write } = useTexts();
  const { namePaper, nameRefusal } = usePaperNames(words);
  const [isRefusing, setIsRefusing] = useState(false);
  const [isAccepting, setIsAccepting] = useState(false);
  const { kind, state, number, lastDay, refusal, othersWithNumber } = paper;
  const name = namePaper(kind);
  const facts: ShownFact[] = [
    { title: "dashboard.paper_number", value: number },
    { title: "dashboard.plate", value: plate },
    { title: "dashboard.paper_last_day", value: lastDay && showDay(lastDay, write) },
  ];

  return (
    <Card title={name}>
      <Actions>
        <Icon name={paperIcon(kind)} />
        <Badge tone={stateTones[state]}>{write(`dashboard.paper_state.${state}`)}</Badge>
        {othersWithNumber > 0 && (
          <Badge tone="bad" icon="triangle-alert">
            {write("dashboard.others_with_number", { count: othersWithNumber })}
          </Badge>
        )}
      </Actions>
      <Facts facts={facts.filter(({ value }) => value)} />
      {refusal && <Help>{refusal.note ?? nameRefusal(refusal.reason)}</Help>}
      <Pictures paper={paper} name={name} />
      {state === "Waiting" && (
        <Actions>
          <Button
            icon="check"
            aria-label={write("dashboard.paper_accept_named", { name })}
            onClick={() => setIsAccepting(true)}
          >
            {write("dashboard.paper_accept")}
          </Button>
          <Button
            look="plain"
            aria-label={write("dashboard.paper_refuse_named", { name })}
            onClick={() => setIsRefusing(true)}
          >
            {write("dashboard.paper_refuse")}
          </Button>
        </Actions>
      )}
      {isAccepting && (
        <Accept
          paper={paper}
          name={name}
          hasLastDay={words.papers.find((known) => known.key === kind)?.hasLastDay ?? false}
          decide={decide}
          onDone={() => setIsAccepting(false)}
        />
      )}
      {isRefusing && (
        <Refuse paper={paper} name={name} words={words} decide={decide} onDone={() => setIsRefusing(false)} />
      )}
    </Card>
  );
}

function Pictures({ paper, name }: { paper: TeamPaper; name: string }) {
  const { write } = useTexts();
  const [opened, setOpened] = useState<OpenedPicture[]>();
  const [isBusy, setIsBusy] = useState(false);
  const [error, setError] = useState<unknown>();

  async function open() {
    setIsBusy(true);

    try {
      setOpened(
        await Promise.all(
          paper.pictures.map(async ({ side, picture }) => ({ side, blob: await openPicture(picture) })),
        ),
      );
      setError(undefined);
    } catch (problem) {
      setError(problem);
    }

    setIsBusy(false);
  }

  if (opened) {
    return (
      <Gallery label={write("dashboard.paper_pictures", { name })}>
        {opened.map(({ side, blob }) => (
          <li key={side}>
            <Media
              blob={blob}
              isVideo={false}
              name={write("dashboard.paper_side_named", {
                name,
                side: write(`dashboard.paper_side.${side}`),
              })}
            />
            <Help>{write(`dashboard.paper_side.${side}`)}</Help>
          </li>
        ))}
      </Gallery>
    );
  }

  return (
    <>
      <Problems error={error} />
      <Button
        look="plain"
        icon="eye"
        isBusy={isBusy}
        aria-label={write("dashboard.paper_show_named", { name })}
        onClick={open}
      >
        {write("dashboard.paper_show")}
      </Button>
    </>
  );
}

interface DecisionProps {
  paper: TeamPaper;
  name: string;
  decide: Decide;
  onDone: () => void;
}

function Accept({ paper, name, hasLastDay, decide, onDone }: DecisionProps & { hasLastDay: boolean }) {
  const { write } = useTexts();

  async function accept({ lastDay }: FormValues) {
    await decide(`${papersPath}/accept`, { id: paper.id, lastDay: lastDay || null });
    onDone();
  }

  return (
    <Dialog title={write("dashboard.paper_accept_named", { name })} onClose={onDone}>
      <Form action="dashboard.paper_accept" send={accept} onCancel={onDone}>
        <Help>{write("dashboard.paper_accept_help")}</Help>
        {hasLastDay && (
          <Field
            name="lastDay"
            type="date"
            label={write("dashboard.paper_last_day")}
            help={write("dashboard.paper_last_day_help")}
            value={paper.lastDay ?? ""}
          />
        )}
      </Form>
    </Dialog>
  );
}

function Refuse({ paper, name, words, decide, onDone }: DecisionProps & { words: PaperWords }) {
  const { write } = useTexts();
  const { nameRefusal } = usePaperNames(words);

  async function refuse({ refusal, note }: FormValues) {
    await decide(`${papersPath}/refuse`, { id: paper.id, refusal, note: note || null });
    onDone();
  }

  return (
    <Dialog title={write("dashboard.paper_refuse_named", { name })} onClose={onDone}>
      <Form action="dashboard.paper_refuse" send={refuse} isDangerous onCancel={onDone}>
        <Help>{write("dashboard.paper_refuse_help")}</Help>
        <Field
          name="refusal"
          label={write("dashboard.paper_refusal")}
          value={words.refusals[0]?.key}
          choices={words.refusals.map(({ key }) => ({ value: key, label: nameRefusal(key) }))}
        />
        <Field
          name="note"
          label={write("dashboard.paper_note")}
          help={write("dashboard.paper_note_help")}
          isLong
        />
      </Form>
    </Dialog>
  );
}
