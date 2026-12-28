import { useTexts } from "@/shared/texts.ts";
import { type Column, Moment, Page, Table } from "@/shared/ui/basics.tsx";
import { Paged, usePaged } from "@/shared/ui/paged.tsx";
import { Decision } from "./Decision.tsx";

interface Recovery {
  id: string;
  accountName: string | null;
  givenName: string;
  oldNumber: string;
  newNumber: string;
  note: string | null;
  requestedAt: string;
  decidableFrom: string;
  objectedAt: string | null;
}

const path = "/admin/recoveries";
const queryKey = ["recoveries"];

export function RecoveriesPage() {
  const { write } = useTexts();
  const waiting = usePaged<Recovery>({ queryKey, path, from: "after", idOf: (request) => request.id });
  const columns: Column<Recovery>[] = [
    { title: "dashboard.given_name", show: (request) => request.givenName },
    {
      title: "dashboard.name_on_account",
      show: (request) => request.accountName ?? write("dashboard.no_account"),
    },
    { title: "dashboard.old_number", show: (request) => request.oldNumber },
    { title: "dashboard.new_number", show: (request) => request.newNumber },
    { title: "dashboard.note", show: (request) => request.note },
    { title: "dashboard.asked_at", show: (request) => <Moment at={request.requestedAt} /> },
    { title: "dashboard.can_decide_from", show: (request) => <Moment at={request.decidableFrom} /> },
    {
      title: "dashboard.objected",
      show: (request) => (request.objectedAt ? <Moment at={request.objectedAt} /> : write("dashboard.no")),
    },
    {
      title: "dashboard.actions",
      show: (request) => (
        <Decision
          path={`${path}/decide`}
          request={{ recoveryId: request.id }}
          target={request.givenName}
          changed={queryKey}
        />
      ),
    },
  ];

  return (
    <Page title={write("dashboard.recoveries")}>
      <p>{write("dashboard.recoveries_help")}</p>
      <Paged query={waiting}>
        {(rows) => (
          <Table
            label={write("dashboard.recoveries")}
            rows={rows}
            columns={columns}
            keyOf={(request) => request.id}
            empty="dashboard.nothing_waits"
          />
        )}
      </Paged>
    </Page>
  );
}
