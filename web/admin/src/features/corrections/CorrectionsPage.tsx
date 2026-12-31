import { useMemo, useState } from "react";
import { useDangerTexts, useKnownTypes } from "@/features/map/dangers.ts";
import type { MapPoint } from "@/shared/map/adapter.ts";
import { MapView } from "@/shared/map/MapView.tsx";
import { useTexts } from "@/shared/texts.ts";
import { Button, Dialog, Moment, Notice, Page } from "@/shared/ui/basics.tsx";
import { Icon } from "@/shared/ui/Icon.tsx";
import type { IconName } from "@/shared/ui/icons.ts";
import { Actions, Badge, Empty, Facts, RowCard, type ShownFact } from "@/shared/ui/layout.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import {
  type CorrectedThing,
  type Correction,
  canBeRight,
  correctionsKey,
  decide,
  useCorrections,
} from "./corrections.ts";

const signs: Record<CorrectedThing, IconName> = {
  Danger: "triangle-alert",
  Landmark: "landmark",
  NewLandmark: "plus",
};

function useCorrectionTexts() {
  const { write } = useTexts();
  const types = useKnownTypes();
  const { nameType, nameDirection } = useDangerTexts(types.data);

  function nameBefore({ thing, before }: Correction) {
    if (before === null) {
      return write("dashboard.correction_gone_short");
    }

    return thing === "Danger" ? nameType(before.name) : before.name;
  }

  const titleOf = (correction: Correction) =>
    canBeRight(correction)
      ? write(`dashboard.correction.${correction.thing}`, {
          name: correction.thing === "NewLandmark" ? (correction.name ?? "") : nameBefore(correction),
        })
      : write("dashboard.correction_gone_title");

  return { titleOf, nameBefore, nameDirection };
}

export function CorrectionsPage() {
  const { write } = useTexts();
  const corrections = useCorrections();
  const [openId, setOpenId] = useState<string>();
  const opened = corrections.data?.find(({ id }) => id === openId);

  return (
    <Page title={write("dashboard.corrections")} help={write("dashboard.corrections_help")}>
      <Loaded query={corrections}>
        {(list) =>
          list.length === 0 ? (
            <Empty>{write("dashboard.no_corrections")}</Empty>
          ) : (
            list.map((correction) => (
              <CorrectionCard
                key={correction.id}
                correction={correction}
                onOpen={() => setOpenId(correction.id)}
              />
            ))
          )
        }
      </Loaded>
      {opened && <CorrectionDialog correction={opened} onClose={() => setOpenId(undefined)} />}
    </Page>
  );
}

function CorrectionCard({ correction, onOpen }: { correction: Correction; onOpen: () => void }) {
  const { write } = useTexts();
  const { titleOf } = useCorrectionTexts();
  const { thing, metres, otherSide, sentAt } = correction;

  return (
    <RowCard
      title={titleOf(correction)}
      sign={<Icon name={signs[thing]} />}
      about={
        <p>
          <Moment at={sentAt} />
        </p>
      }
      state={
        <>
          {metres !== null && (
            <Badge tone="info">{write("dashboard.correction_moved", { metres: Math.round(metres) })}</Badge>
          )}
          {otherSide && <Badge tone="warn">{write("dashboard.correction_other_side")}</Badge>}
          {!canBeRight(correction) && <Badge>{write("dashboard.correction_gone_short")}</Badge>}
        </>
      }
      actions={
        <Button look="plain" onClick={onOpen}>
          {write("dashboard.open")}
        </Button>
      }
    />
  );
}

function CorrectionDialog({ correction, onClose }: { correction: Correction; onClose: () => void }) {
  const { write } = useTexts();
  const { titleOf, nameBefore, nameDirection } = useCorrectionTexts();
  const change = useChange(correctionsKey);
  const { id, thing, name, before, latitude, longitude, metres, otherSide, note } = correction;
  const start = useMemo(() => ({ latitude, longitude }), [latitude, longitude]);
  const old = write("dashboard.correction_old");
  const next = write("dashboard.correction_new");
  const points = useMemo<MapPoint[]>(
    () => [
      ...(before ? [{ id: "old", title: old, look: "quiet" as const, ...before.place }] : []),
      { id: "new", title: next, look: "pin", latitude, longitude },
    ],
    [before, latitude, longitude, old, next],
  );
  const isRenamed = thing === "Landmark" && before !== null && name !== null && name !== before.name;
  const facts: ShownFact[] = [
    ...(before ? [{ title: "dashboard.correction_known" as const, value: nameBefore(correction) }] : []),
    ...(isRenamed ? [{ title: "dashboard.correction_new_name" as const, value: name }] : []),
    ...(metres === null
      ? []
      : [
          {
            title: "dashboard.correction_distance" as const,
            value: write("dashboard.metres", { metres: Math.round(metres) }),
          },
        ]),
    ...(before && otherSide
      ? [{ title: "dashboard.correction_direction" as const, value: nameDirection(before.direction) }]
      : []),
    ...(note ? [{ title: "dashboard.note" as const, value: note }] : []),
  ];

  const send = (isRight: boolean) => async (reason: string) => {
    await change(() => decide(id, isRight, reason));
    onClose();
  };

  return (
    <Dialog title={titleOf(correction)} isWide onClose={onClose}>
      {!canBeRight(correction) && <Notice tone="warn">{write("dashboard.correction_gone")}</Notice>}
      <MapView points={points} start={start} />
      <Facts facts={facts} />
      {before && otherSide && <p>{write("dashboard.correction_turns")}</p>}
      <Actions>
        {canBeRight(correction) && (
          <ReasonButton
            text="dashboard.correction_right"
            title={write("dashboard.correction_right")}
            help="dashboard.correction_right_help"
            send={send(true)}
          />
        )}
        <ReasonButton
          text="dashboard.correction_wrong"
          title={write("dashboard.correction_wrong")}
          isDangerous
          send={send(false)}
        />
      </Actions>
    </Dialog>
  );
}
