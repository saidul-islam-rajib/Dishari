import { useState } from "react";
import { useIsAllowed } from "@/shared/permissions.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Notice, Problems } from "@/shared/ui/basics.tsx";
import { Chooser } from "@/shared/ui/form.tsx";
import { Fields } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import { changeExample, type GuideKind, guideKey, settleMarks, useGuide } from "./guide.ts";
import { useChoiceNames } from "./Marker.tsx";

export function GuideAdder({ pictureId }: { pictureId: string }) {
  return useIsAllowed(settleMarks) ? <Adder pictureId={pictureId} /> : null;
}

function Adder({ pictureId }: { pictureId: string }) {
  const known = useGuide();

  return <Loaded query={known}>{({ guide }) => <Choice kinds={guide.kinds} pictureId={pictureId} />}</Loaded>;
}

function Choice({ kinds, pictureId }: { kinds: GuideKind[]; pictureId: string }) {
  const { write } = useTexts();
  const { list } = useChoiceNames();
  const change = useChange(guideKey);
  const [kind, setKind] = useState(kinds[0]?.key ?? "");
  const [isAdded, setIsAdded] = useState(false);
  const [problem, setProblem] = useState<unknown>();

  async function add() {
    setProblem(undefined);
    setIsAdded(false);

    try {
      await change(() => changeExample(kind, pictureId, true));
      setIsAdded(true);
    } catch (failure) {
      setProblem(failure);
    }
  }

  return (
    <>
      <Fields>
        <Chooser
          label={write("dashboard.guide_add")}
          value={kind}
          choices={list(kinds.map(({ key, names }) => ({ key, texts: names })))}
          onChoose={(next) => {
            setKind(next);
            setIsAdded(false);
          }}
        />
        <Button look="plain" onClick={add}>
          {write("dashboard.guide_add_button")}
        </Button>
      </Fields>
      <Problems error={problem} />
      {isAdded && <Notice tone="good">{write("dashboard.guide_added")}</Notice>}
    </>
  );
}
