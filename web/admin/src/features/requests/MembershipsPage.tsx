import { hasText, useTexts } from "@/shared/texts.ts";
import { type Column, Moment, Page, Table } from "@/shared/ui/basics.tsx";
import { Paged, usePaged } from "@/shared/ui/paged.tsx";
import { Decision } from "./Decision.tsx";

interface Membership {
  id: string;
  accountName: string | null;
  type: string;
  askedAt: string;
}

const path = "/admin/memberships";
const queryKey = ["memberships"];

export function MembershipsPage() {
  const { write } = useTexts();
  const waiting = usePaged<Membership>({ queryKey, path, from: "after", idOf: (request) => request.id });
  const nameType = (type: string) => {
    const key = `user_type.${type}`;
    return hasText(key) ? write(key) : type;
  };
  const columns: Column<Membership>[] = [
    { title: "dashboard.name", show: (request) => request.accountName },
    { title: "dashboard.user_type", show: (request) => nameType(request.type) },
    { title: "dashboard.asked_at", show: (request) => <Moment at={request.askedAt} /> },
    {
      title: "dashboard.actions",
      show: (request) => (
        <Decision
          path={`${path}/decide`}
          request={{ membershipId: request.id }}
          target={request.accountName ?? nameType(request.type)}
          changed={queryKey}
        />
      ),
    },
  ];

  return (
    <Page title={write("dashboard.memberships")} help={write("dashboard.memberships_help")}>
      <Paged query={waiting}>
        {(rows) => (
          <Table
            label={write("dashboard.memberships")}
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
