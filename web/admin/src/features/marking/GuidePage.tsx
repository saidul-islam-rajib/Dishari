import { useState } from "react";
import { useIsAllowed } from "@/shared/permissions.ts";
import { type TextKey, useTexts } from "@/shared/texts.ts";
import { Button, type Column, Page, Problems, Table } from "@/shared/ui/basics.tsx";
import { Badge, Board, Card, Gallery, Group, Help, OutsideLink, PlainList } from "@/shared/ui/layout.tsx";
import { Media } from "@/shared/ui/Media.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import {
  changeExample,
  type GuideKind,
  guideGroups,
  guideKey,
  type PictureGuide,
  type SizeLevel,
  settleMarks,
  useGuide,
} from "./guide.ts";
import { useChoiceNames } from "./Marker.tsx";
import { usePicture } from "./marking.ts";

export function GuidePage() {
  const { write } = useTexts();
  const known = useGuide();

  return (
    <Page title={write("dashboard.guide")} help={write("dashboard.guide_help")}>
      <Loaded query={known}>{(found) => <Guide {...found} />}</Loaded>
    </Page>
  );
}

function Guide({ guide, examples }: PictureGuide) {
  const { write } = useTexts();
  const { nameChoice } = useChoiceNames();

  return (
    <>
      {guideGroups.map((group) => (
        <Group key={group} title={write(`dashboard.guide.${group}`)}>
          <Board>
            {guide.kinds
              .filter((kind) => kind.group === group)
              .map((kind) => (
                <Kind
                  key={kind.key}
                  kind={kind}
                  pictures={examples
                    .filter((example) => example.kind === kind.key)
                    .map((example) => example.pictureId)}
                />
              ))}
          </Board>
        </Group>
      ))}
      <Sizes levels={guide.sizes.levels} />
      <Group title={write("dashboard.guide_sources")}>
        <PlainList>
          {guide.sources.map((source) => (
            <li key={source.key}>
              <OutsideLink to={source.link}>{nameChoice(source)}</OutsideLink>
            </li>
          ))}
        </PlainList>
      </Group>
    </>
  );
}

function Kind({ kind, pictures }: { kind: GuideKind; pictures: string[] }) {
  const { write, language } = useTexts();
  const { nameChoice } = useChoiceNames();
  const name = nameChoice({ key: kind.key, texts: kind.names });

  return (
    <Card title={name}>
      <p>{(kind.texts[language] ?? Object.values(kind.texts)[0])?.about}</p>
      {kind.group === "Danger" &&
        (kind.word ? (
          <div>
            <Badge tone="info">{write("dashboard.guide_word", { word: kind.word.text })}</Badge>
          </div>
        ) : (
          <Help>{write("dashboard.guide_no_word")}</Help>
        ))}
      {pictures.length === 0 ? (
        <Help>{write("dashboard.guide_no_picture")}</Help>
      ) : (
        <Gallery label={write("dashboard.guide_examples", { name })}>
          {pictures.map((id, index) => (
            <li key={id}>
              <Example
                kind={kind.key}
                id={id}
                name={write("dashboard.guide_example", { number: index + 1, name })}
              />
            </li>
          ))}
        </Gallery>
      )}
    </Card>
  );
}

function Example({ kind, id, name }: { kind: string; id: string; name: string }) {
  const { write } = useTexts();
  const mayChange = useIsAllowed(settleMarks);
  const picture = usePicture(`guide/${id}`);
  const change = useChange(guideKey);
  const [problem, setProblem] = useState<unknown>();

  return (
    <>
      <Loaded query={picture}>{(blob) => <Media blob={blob} isVideo={false} name={name} />}</Loaded>
      <Problems error={problem} />
      {mayChange && (
        <Button look="plain" onClick={() => change(() => changeExample(kind, id, false)).catch(setProblem)}>
          {write("dashboard.guide_remove")}
        </Button>
      )}
    </>
  );
}

function Sizes({ levels }: { levels: SizeLevel[] }) {
  const { write } = useTexts();
  const { nameChoice } = useChoiceNames();
  const range = (pick: (level: SizeLevel) => number) => (level: SizeLevel) => {
    const next = levels[levels.indexOf(level) + 1];
    const from = pick(level);

    if (!next) {
      return write("dashboard.guide_from", { from });
    }

    return from === 0
      ? write("dashboard.guide_under", { to: pick(next) })
      : write("dashboard.guide_between", { from, to: pick(next) });
  };
  const columns: Column<SizeLevel>[] = [
    { title: "dashboard.guide_level", show: nameChoice },
    { title: "dashboard.guide_depth", show: range(({ fromDepthMm }) => fromDepthMm) },
    { title: "dashboard.guide_width", show: range(({ fromWidthMm }) => fromWidthMm) },
  ];

  return (
    <Group title={write("dashboard.guide_sizes")} help={write("dashboard.guide_sizes_help")}>
      <Table
        label={write("dashboard.guide_level")}
        rows={levels}
        columns={columns}
        keyOf={({ key }) => key}
        empty={"dashboard.guide_no_picture" satisfies TextKey}
      />
    </Group>
  );
}
