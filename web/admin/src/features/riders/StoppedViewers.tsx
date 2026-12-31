import { useQuery } from "@tanstack/react-query";
import { callEvidence, readEvidence } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { type Column, Moment, Table } from "@/shared/ui/basics.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import { type StoppedViewer, shortId, viewersKey, viewersPath } from "./riders.ts";

export function StoppedViewers() {
  const { write } = useTexts();
  const change = useChange(viewersKey);
  const stopped = useQuery({
    queryKey: viewersKey,
    queryFn: () => readEvidence<StoppedViewer[]>(`${viewersPath}/stopped`),
  });
  const resume = (accountId: string) => (reason: string) =>
    change(() => callEvidence("POST", `${viewersPath}/resume`, { accountId, reason }));
  const columns: Column<StoppedViewer>[] = [
    { title: "dashboard.team_member", show: ({ accountId }) => shortId(accountId) },
    { title: "dashboard.stopped_at", show: ({ stoppedAt }) => <Moment at={stoppedAt} /> },
    { title: "dashboard.ends_at", show: ({ endsAt }) => <Moment at={endsAt} /> },
    {
      title: "dashboard.actions",
      show: ({ accountId, mayDecide }) =>
        mayDecide ? (
          <ReasonButton
            text="dashboard.resume_viewing"
            title={write("dashboard.resume_viewing_named", { id: shortId(accountId) })}
            help="dashboard.resume_viewing_help"
            send={resume(accountId)}
          />
        ) : (
          write("misuse.own_account")
        ),
    },
  ];

  return (
    <Loaded query={stopped}>
      {(rows) =>
        rows.length > 0 && (
          <>
            <h2>{write("dashboard.stopped_viewers")}</h2>
            <Table
              label={write("dashboard.stopped_viewers")}
              rows={rows}
              columns={columns}
              keyOf={({ accountId }) => accountId}
              empty="dashboard.nothing_waits"
            />
          </>
        )
      }
    </Loaded>
  );
}
