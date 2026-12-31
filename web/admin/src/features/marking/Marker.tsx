import { type ReactNode, useState } from "react";
import { useTexts } from "@/shared/texts.ts";
import { Button } from "@/shared/ui/basics.tsx";
import type { Box } from "@/shared/ui/boxes.ts";
import { Chooser, Tick } from "@/shared/ui/form.tsx";
import { Actions, Group, Help, PlainList, Split, Toolbar } from "@/shared/ui/layout.tsx";
import { PictureBoxes, type Zoom, zooms } from "@/shared/ui/PictureBoxes.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { type Choice, type MarkedBox, type Marking, type MarkingChoices, usePicture } from "./marking.ts";

interface MarkerProps {
  file: string;
  choices: MarkingChoices;
  start: Marking;
  actions: (marking: Marking) => ReactNode;
}

interface OneBox extends MarkedBox {
  id: string;
}

const newBox: Box = { left: 0.4, top: 0.4, width: 0.2, height: 0.2 };

const withId = (box: MarkedBox): OneBox => ({ ...box, id: crypto.randomUUID() });

export function useChoiceNames() {
  const { language } = useTexts();
  const nameChoice = ({ key, texts }: Choice) => (texts[language] ?? Object.values(texts)[0])?.name ?? key;
  const list = (choices: Choice[]) =>
    choices.map((choice) => ({ value: choice.key, label: nameChoice(choice) }));
  return { nameChoice, list };
}

export function Marker({ file, choices, start, actions }: MarkerProps) {
  const { write } = useTexts();
  const { list } = useChoiceNames();
  const picture = usePicture(file);
  const [boxes, setBoxes] = useState(() => start.boxes.map(withId));
  const [chosen, setChosen] = useState<string>();
  const [zoom, setZoom] = useState<Zoom>(zooms[0]);
  const [isDrawing, setIsDrawing] = useState(false);
  const [light, setLight] = useState(start.light ?? "");
  const [weather, setWeather] = useState(start.weather ?? "");
  const [hindrances, setHindrances] = useState(start.hindrances);
  const types = list([...choices.dangers, ...choices.lookalikes]);
  const [type, setType] = useState(types[0]?.value ?? "");
  const isFull = boxes.length >= choices.mostBoxes;
  const none = { value: "", label: write("dashboard.choose") };

  const nameBox = (box: MarkedBox, index: number) =>
    write("dashboard.box_name", {
      number: index + 1,
      name: types.find(({ value }) => value === box.type)?.label ?? box.type,
    });

  function add(box: Box) {
    if (!isFull) {
      const added = withId({ ...box, type });
      setBoxes([...boxes, added]);
      setChosen(added.id);
      setIsDrawing(false);
    }
  }

  const change = (id: string, next: Partial<MarkedBox>) =>
    setBoxes(boxes.map((box) => (box.id === id ? { ...box, ...next } : box)));

  const remove = (id: string) => setBoxes(boxes.filter((box) => box.id !== id));

  const toggle = (key: string) =>
    setHindrances(hindrances.includes(key) ? hindrances.filter((one) => one !== key) : [...hindrances, key]);

  const marking: Marking = {
    answer: "Seen",
    boxes: boxes.map(({ id: _, ...box }) => box),
    light: light || null,
    weather: weather || null,
    hindrances,
  };

  return (
    <Split
      side={
        <>
          <Group title={write("dashboard.boxes", { count: boxes.length })}>
            {boxes.length === 0 && <Help>{write("dashboard.no_boxes")}</Help>}
            <PlainList>
              {boxes.map((box, index) => (
                <li key={box.id}>
                  <Chooser
                    label={write("dashboard.box_type", { number: index + 1 })}
                    value={box.type}
                    choices={types}
                    onChoose={(next) => {
                      change(box.id, { type: next });
                      setType(next);
                    }}
                  />
                  <Button
                    look="plain"
                    aria-label={write("dashboard.remove_box", { name: nameBox(box, index) })}
                    onClick={() => remove(box.id)}
                  >
                    {write("dashboard.remove")}
                  </Button>
                </li>
              ))}
            </PlainList>
          </Group>
          <Group title={write("dashboard.light_and_weather")}>
            <Chooser
              label={write("dashboard.light")}
              value={light}
              choices={[none, ...list(choices.lights)]}
              onChoose={setLight}
            />
            <Chooser
              label={write("dashboard.weather")}
              value={weather}
              choices={[none, ...list(choices.weathers)]}
              onChoose={setWeather}
            />
            {list(choices.hindrances).map(({ value, label }) => (
              <Tick
                key={value}
                label={label}
                isChecked={hindrances.includes(value)}
                onChange={() => toggle(value)}
              />
            ))}
          </Group>
        </>
      }
    >
      <Toolbar
        end={
          <>
            <Button look="plain" aria-pressed={isDrawing} onClick={() => setIsDrawing(!isDrawing)}>
              {write("dashboard.draw_box")}
            </Button>
            <Button look="plain" aria-disabled={isFull} onClick={() => add(newBox)}>
              {write("dashboard.add_box")}
            </Button>
          </>
        }
      >
        <Chooser
          label={write("dashboard.zoom")}
          value={zoom}
          choices={zooms.map((value) => ({ value, label: write("dashboard.zoom_times", { times: value }) }))}
          onChoose={(value) => setZoom(value as Zoom)}
        />
      </Toolbar>
      <Loaded query={picture}>
        {(blob) => (
          <PictureBoxes
            picture={blob}
            name={write("dashboard.picture_to_mark")}
            help={write("dashboard.box_keys")}
            zoom={zoom}
            boxes={boxes.map((box, index) => ({ ...box, name: nameBox(box, index) }))}
            chosen={chosen}
            smallestSide={choices.smallestSide}
            isDrawing={isDrawing}
            onChoose={setChosen}
            onDraw={add}
            onChange={change}
            onRemove={remove}
          />
        )}
      </Loaded>
      <Help>{write("dashboard.marking_rules")}</Help>
      <Actions>{actions(marking)}</Actions>
    </Split>
  );
}
