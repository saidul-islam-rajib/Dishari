import { saveFile } from "@/shared/saveFile.ts";
import { callEvidence, fetchEvidenceFile, readEvidence } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Moment, Page } from "@/shared/ui/basics.tsx";
import { Actions, Card, Empty, Facts, Help } from "@/shared/ui/layout.tsx";
import { Paged, usePaged } from "@/shared/ui/paged.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { useChange } from "@/shared/useChange.ts";
import { type PictureSet, setsKey, setsPath, useNames, useNumbers } from "./models.ts";

export function SetsPage() {
  const { write } = useTexts();
  const change = useChange(setsKey);
  const sets = usePaged<PictureSet>({
    queryKey: setsKey,
    path: setsPath,
    from: "before",
    idOf: ({ number }) => String(number),
    load: readEvidence,
  });

  return (
    <Page
      title={write("dashboard.sets")}
      help={write("dashboard.sets_help")}
      actions={
        <ReasonButton
          text="dashboard.make_set"
          title={write("dashboard.make_set")}
          help="dashboard.make_set_help"
          send={(reason) => change(() => callEvidence("POST", setsPath, { reason }))}
        />
      }
    >
      <Paged query={sets}>
        {(rows) =>
          rows.length === 0 ? (
            <Empty>{write("dashboard.no_sets")}</Empty>
          ) : (
            rows.map((set) => <SetCard key={set.number} set={set} />)
          )
        }
      </Paged>
    </Page>
  );
}

function SetCard({ set }: { set: PictureSet }) {
  const { write } = useTexts();
  const { showCount, showList } = useNumbers();
  const nameOf = useNames();
  const { number, madeAt, left, counts, rare } = set;
  const { pictures, empty } = counts;
  const deleted = pictures.learning + pictures.tuning + pictures.hidden - left;

  const download = async (reason: string) =>
    saveFile(
      await fetchEvidenceFile(`${setsPath}/download`, { number, reason }),
      write("dashboard.set_file", { number }),
    );
  const showSide = (side: "learning" | "tuning" | "hidden") => (
    <>
      {showCount(pictures[side])}
      <Help>{write("dashboard.pictures_without", { count: showCount(empty[side]) })}</Help>
    </>
  );

  return (
    <Card title={write("dashboard.set_number", { number })}>
      <Facts
        facts={[
          { title: "dashboard.made_at", value: <Moment at={madeAt} /> },
          { title: "dashboard.pictures_learning", value: showSide("learning") },
          { title: "dashboard.pictures_tuning", value: showSide("tuning") },
          { title: "dashboard.pictures_hidden", value: showSide("hidden") },
        ]}
      />
      {deleted > 0 && <Help>{write("dashboard.pictures_deleted", { count: showCount(deleted) })}</Help>}
      {rare.length > 0 && (
        <Help>{write("dashboard.rare_in_set", { names: showList(rare.map(nameOf)) })}</Help>
      )}
      <Actions>
        <ReasonButton
          text="dashboard.download_set"
          title={write("dashboard.download_set_named", { number })}
          help="dashboard.download_set_help"
          send={download}
        />
      </Actions>
    </Card>
  );
}
