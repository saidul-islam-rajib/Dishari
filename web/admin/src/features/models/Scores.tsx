import { findText, useTexts } from "@/shared/texts.ts";
import { type Column, Table } from "@/shared/ui/basics.tsx";
import { Aside, Group, Help } from "@/shared/ui/layout.tsx";
import { type ModelFacts, type NamedScore, type OtherModel, useNames, useNumbers } from "./models.ts";

export function Scores({ facts }: { facts: ModelFacts }) {
  const { write } = useTexts();
  const { showScore, showTime, showCount, showList } = useNumbers();
  const nameOf = useNames();
  const { scores, comparison, set } = facts;
  const reason = findText(`model.reason.${comparison.reason}`);

  const scoreColumns: Column<NamedScore>[] = [
    { title: "dashboard.name", show: ({ name }) => nameOf(name) },
    { title: "dashboard.pictures", show: ({ pictures }) => showCount(pictures) },
    { title: "dashboard.holes_found", show: ({ found }) => showScore(found) },
    {
      title: "dashboard.warnings_right",
      show: ({ right, enough }) => (
        <>
          {showScore(right)} {!enough && <Aside>{write("dashboard.few_pictures")}</Aside>}
        </>
      ),
    },
  ];
  const otherColumns: Column<OtherModel>[] = [
    { title: "dashboard.name", show: ({ name }) => name },
    { title: "dashboard.total_score", show: ({ total }) => showScore(total) },
    { title: "dashboard.holes_found", show: ({ found }) => showScore(found) },
    { title: "dashboard.warnings_right", show: ({ right }) => showScore(right) },
    { title: "dashboard.time_a_picture", show: ({ seconds }) => showTime(seconds) },
  ];

  return (
    <>
      {set.missing.length > 0 && (
        <Help>{write("dashboard.missing_from_set", { names: showList(set.missing.map(nameOf)) })}</Help>
      )}
      <Group title={write("dashboard.scores_by_type")}>
        <Table
          rows={scores.types}
          columns={scoreColumns}
          keyOf={({ name }) => name}
          empty="dashboard.nothing_to_compare"
        />
      </Group>
      <Group title={write("dashboard.scores_by_condition")}>
        <Table
          rows={scores.conditions}
          columns={scoreColumns}
          keyOf={({ name }) => name}
          empty="dashboard.nothing_to_compare"
        />
      </Group>
      <Group title={write("dashboard.taken_for_holes")}>
        <Table
          rows={scores.mistaken}
          columns={[
            { title: "dashboard.name", show: ({ name }) => nameOf(name) },
            { title: "dashboard.times", show: ({ times }) => showCount(times) },
          ]}
          keyOf={({ name }) => name}
          empty="dashboard.nothing_to_compare"
        />
      </Group>
      <Group title={write("dashboard.compared_models")}>
        <Help>
          {reason && write(reason)} {!comparison.sure && write("dashboard.not_sure_better")}
        </Help>
        <Table
          rows={comparison.others}
          columns={otherColumns}
          keyOf={({ name }) => name}
          empty="dashboard.nothing_to_compare"
        />
      </Group>
    </>
  );
}
