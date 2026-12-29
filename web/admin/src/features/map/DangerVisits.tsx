import { ReportFiles } from "@/features/reviews/ReportFiles.tsx";
import type { ReportFile } from "@/features/reviews/reviews.ts";
import { useIsAllowed } from "@/shared/permissions.ts";
import { readEvidence } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { type Column, Moment, Table } from "@/shared/ui/basics.tsx";
import { Paged, usePaged } from "@/shared/ui/paged.tsx";

interface DangerVisit {
  id: string;
  result: "Found" | "Repaired";
  accuracyMetres: number;
  seenAt: string;
  file: ReportFile;
}

const columns: Column<DangerVisit>[] = [
  { title: "dashboard.when", show: ({ seenAt }) => <Moment at={seenAt} /> },
  { title: "dashboard.visit_result", show: ({ result }) => <VisitResult result={result} /> },
  { title: "dashboard.visit_photo", show: ({ file }) => <ReportFiles files={[file]} /> },
];

function VisitResult({ result }: Pick<DangerVisit, "result">) {
  const { write } = useTexts();
  return write(`dashboard.visit_result.${result}`);
}

export function DangerVisits({ id }: { id: string }) {
  return useIsAllowed("reports.review") ? <Visits id={id} /> : null;
}

function Visits({ id }: { id: string }) {
  const { write } = useTexts();
  const visits = usePaged<DangerVisit>({
    queryKey: ["visits", id],
    path: `/admin/holes/${id}/visits`,
    from: "after",
    idOf: (visit) => visit.id,
    load: readEvidence,
  });

  return (
    <Paged query={visits}>
      {(rows) => (
        <Table
          label={write("dashboard.visits")}
          columns={columns}
          rows={rows}
          keyOf={(visit) => visit.id}
          empty="dashboard.no_visits"
        />
      )}
    </Paged>
  );
}
