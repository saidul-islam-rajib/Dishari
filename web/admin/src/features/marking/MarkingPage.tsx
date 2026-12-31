import { useState } from "react";
import { callEvidence } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Page, Problems } from "@/shared/ui/basics.tsx";
import { Help } from "@/shared/ui/layout.tsx";
import { Panel } from "@/shared/ui/Panel.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useTurn } from "@/shared/useTurn.ts";
import { GuideAdder } from "./GuideAdder.tsx";
import { Marker } from "./Marker.tsx";
import {
  cantTell,
  keepEvery,
  type Marking,
  type MarkingChoices,
  type MarkingTurn,
  notHeld,
  nothingMarked,
  trainingPath,
  useMarkingChoices,
} from "./marking.ts";

export function MarkingPage() {
  const { write } = useTexts();
  const choices = useMarkingChoices();

  return (
    <Page title={write("dashboard.marking")} help={write("dashboard.marking_help")}>
      <Loaded query={choices}>{(known) => <NextPicture choices={known} />}</Loaded>
    </Page>
  );
}

function NextPicture({ choices }: { choices: MarkingChoices }) {
  const { write } = useTexts();
  const { turn, error, isTaking, take, giveBack, isLost } = useTurn<MarkingTurn>({
    path: trainingPath,
    lostCode: notHeld,
    keepEvery,
    idOf: ({ picture }) => picture?.id,
  });
  const [last, setLast] = useState(nothingMarked);
  const [problem, setProblem] = useState<unknown>();
  const [isSending, setIsSending] = useState(false);
  const id = turn?.picture?.id;

  async function send(marking: Marking) {
    if (!id || isSending) {
      return;
    }

    setIsSending(true);
    setProblem(undefined);

    try {
      await callEvidence("POST", `${trainingPath}/mark`, { ...marking, id });

      if (marking.answer === "Seen") {
        setLast({ ...marking, boxes: [] });
      }

      await take();
    } catch (failure) {
      if (!isLost(id, failure)) {
        setProblem(failure);
      }
    } finally {
      setIsSending(false);
    }
  }

  const nextButton = (
    <Button onClick={take} isBusy={isTaking}>
      {write("dashboard.take_picture")}
    </Button>
  );

  return (
    <>
      <Problems error={error ?? problem} />
      {turn && id ? (
        <Panel key={id} title={write("dashboard.pictures_waiting", { count: turn.waiting })}>
          <Marker
            file={`pictures/${id}`}
            choices={choices}
            start={last}
            actions={(marking) => (
              <>
                <Button isBusy={isSending} onClick={() => send(marking)}>
                  {write(marking.boxes.length > 0 ? "dashboard.save_marks" : "dashboard.save_nothing")}
                </Button>
                <Button look="plain" isBusy={isSending} onClick={() => send(cantTell)}>
                  {write("dashboard.cant_tell")}
                </Button>
                <Button look="plain" onClick={giveBack}>
                  {write("dashboard.give_back")}
                </Button>
              </>
            )}
          />
          <GuideAdder pictureId={id} />
        </Panel>
      ) : turn ? (
        <Panel title={write("dashboard.pictures_none")}>
          <Help>{write("dashboard.pictures_none_help")}</Help>
          {nextButton}
        </Panel>
      ) : (
        nextButton
      )}
    </>
  );
}
