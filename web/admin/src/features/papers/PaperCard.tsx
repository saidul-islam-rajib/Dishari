import { useState } from "react";
import { useTexts } from "@/shared/texts.ts";
import { Button, Dialog, showDay } from "@/shared/ui/basics.tsx";
import { Field, Form, type FormValues } from "@/shared/ui/form.tsx";
import { Icon } from "@/shared/ui/Icon.tsx";
import { paperIcon } from "@/shared/ui/icons.ts";
import { Actions, Badge, Card, Facts, Help, type ShownFact } from "@/shared/ui/layout.tsx";
import { OpenPictures } from "./OpenPictures.tsx";
import type { Decide } from "./PersonCheck.tsx";
import { type PaperWords, papersPath, stateTones, type TeamPaper, usePaperNames } from "./papers.ts";
import { RefuseDialog } from "./RefuseDialog.tsx";

interface PaperCardProps {
  paper: TeamPaper;
  plate: string | undefined;
  words: PaperWords;
  decide: Decide;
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
      <OpenPictures
        name={name}
        pictures={paper.pictures.map(({ side, picture }) => ({
          id: picture,
          label: write(`dashboard.paper_side.${side}`),
        }))}
      />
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
        <RefuseDialog
          title={write("dashboard.paper_refuse_named", { name })}
          help="dashboard.paper_refuse_help"
          refusals={words.refusals}
          send={(answer) => decide(`${papersPath}/refuse`, { id: paper.id, ...answer })}
          onDone={() => setIsRefusing(false)}
        />
      )}
    </Card>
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
