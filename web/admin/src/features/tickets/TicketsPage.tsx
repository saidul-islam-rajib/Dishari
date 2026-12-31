import { useState } from "react";
import { callSupport } from "@/shared/session.ts";
import { type TextKey, useTexts } from "@/shared/texts.ts";
import { Button, Dialog, Moment, Notice, Page } from "@/shared/ui/basics.tsx";
import { Chooser, Field, Form, type FormValues } from "@/shared/ui/form.tsx";
import { Icon } from "@/shared/ui/Icon.tsx";
import type { IconName } from "@/shared/ui/icons.ts";
import { Badge, Empty, Filters, Group, RowCard } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import { useOwnId } from "@/shared/useWatched.ts";
import { TicketDetails } from "./TicketDetails.tsx";
import {
  type TicketKind,
  type TicketMember,
  type TicketRow,
  type TicketState,
  ticketsKey,
  ticketsPath,
  useMembers,
  useTickets,
} from "./tickets.ts";

const signs: Record<TicketKind, IconName> = {
  Hurt: "siren",
  Safety: "shield-check",
  Danger: "triangle-alert",
  Account: "users",
  App: "smartphone",
  Fake: "shield-check",
  Other: "message-circle",
  Ride: "motorbike",
};

const groups: { state: TicketState; title: TextKey; empty: TextKey }[] = [
  { state: "Open", title: "dashboard.tickets_open", empty: "dashboard.tickets_open_none" },
  { state: "Answered", title: "dashboard.tickets_answered", empty: "dashboard.tickets_answered_none" },
  { state: "Closed", title: "dashboard.tickets_closed", empty: "dashboard.tickets_closed_none" },
];

const owners = ["all", "mine"] as const;

export function TicketsPage() {
  const { write } = useTexts();
  const tickets = useTickets();
  const members = useMembers();
  const ownId = useOwnId();
  const [owner, setOwner] = useState<string>("all");
  const [openId, setOpenId] = useState<string>();
  const [isNaming, setIsNaming] = useState(false);
  const own = members.data?.find(({ accountId }) => accountId === ownId);
  const opened = tickets.data?.find(({ id }) => id === openId);
  const isShown = (ticket: TicketRow) => owner === "all" || ticket.inCharge === ownId;

  return (
    <Page
      title={write("dashboard.tickets")}
      help={write("dashboard.tickets_help")}
      actions={
        <Button look="plain" onClick={() => setIsNaming(true)}>
          {write("dashboard.own_name")}
        </Button>
      }
    >
      {own?.name === null && <Notice tone="warn">{write("dashboard.own_name_missing")}</Notice>}
      <Filters>
        <Chooser
          label={write("dashboard.ticket_owner")}
          value={owner}
          choices={owners.map((value) => ({ value, label: write(`dashboard.ticket_owner.${value}`) }))}
          onChoose={setOwner}
        />
      </Filters>
      <Loaded query={tickets}>
        {(list) =>
          groups.map(({ state, title, empty }) => {
            const rows = list.filter((ticket) => ticket.state === state && isShown(ticket));

            return (
              <Group key={state} title={write(title)}>
                {rows.length === 0 && <Empty>{write(empty)}</Empty>}
                {rows.map((ticket) => (
                  <TicketCard
                    key={ticket.id}
                    ticket={ticket}
                    members={members.data ?? []}
                    onOpen={() => setOpenId(ticket.id)}
                  />
                ))}
              </Group>
            );
          })
        }
      </Loaded>
      {opened && (
        <Dialog title={titleOf(opened, write)} isWide onClose={() => setOpenId(undefined)}>
          <TicketDetails id={opened.id} members={members.data ?? []} />
        </Dialog>
      )}
      {isNaming && <NameDialog name={own?.name ?? ""} onClose={() => setIsNaming(false)} />}
    </Page>
  );
}

const titleOf = (ticket: TicketRow, write: ReturnType<typeof useTexts>["write"]) =>
  write("dashboard.ticket_title", {
    number: ticket.number,
    kind: write(
      ticket.complaint ? (`complaint.${ticket.complaint}` as TextKey) : `app.talk_kind.${ticket.kind}`,
    ),
  });

interface TicketCardProps {
  ticket: TicketRow;
  members: TicketMember[];
  onOpen: () => void;
}

function TicketCard({ ticket, members, onOpen }: TicketCardProps) {
  const { write } = useTexts();
  const ownId = useOwnId();
  const isOwn = ticket.inCharge === ownId;
  const name = members.find(({ accountId }) => accountId === ticket.inCharge)?.name;

  return (
    <RowCard
      title={titleOf(ticket, write)}
      sign={<Icon name={signs[ticket.kind]} />}
      about={
        <>
          <p>
            {write("dashboard.ticket_asked")} <Moment at={ticket.openedAt} />
          </p>
          {ticket.answerBy && (
            <p>
              {write("dashboard.ticket_answer_by")} <Moment at={ticket.answerBy} />
            </p>
          )}
        </>
      }
      state={
        <>
          {ticket.isSerious && <Badge tone="bad">{write("dashboard.ticket_serious")}</Badge>}
          {ticket.isSecondLook && <Badge tone="warn">{write("dashboard.ticket_second_look")}</Badge>}
          {ticket.isLate && <Badge tone="bad">{write("dashboard.ticket_late")}</Badge>}
          {ticket.wantsCall && <Badge tone="info">{write("dashboard.ticket_wants_call")}</Badge>}
          <Badge tone={ticket.inCharge === null ? "warn" : isOwn ? "good" : "quiet"}>
            {ticket.inCharge === null
              ? write("dashboard.ticket_nobody")
              : isOwn
                ? write("dashboard.you")
                : (name ?? write("dashboard.another_member"))}
          </Badge>
        </>
      }
      actions={
        <Button look={isOwn && ticket.state === "Open" ? "main" : "plain"} onClick={onOpen}>
          {write("dashboard.open")}
        </Button>
      }
    />
  );
}

function NameDialog({ name, onClose }: { name: string; onClose: () => void }) {
  const { write } = useTexts();
  const change = useChange(ticketsKey);

  async function save({ name: chosen }: FormValues) {
    await change(() => callSupport("POST", `${ticketsPath}/name`, { name: chosen }));
    onClose();
  }

  return (
    <Dialog title={write("dashboard.own_name")} onClose={onClose}>
      <Form action="dashboard.save_name" send={save} onCancel={onClose}>
        <Field
          name="name"
          label={write("dashboard.own_name")}
          help={write("dashboard.own_name_help")}
          value={name}
        />
      </Form>
    </Dialog>
  );
}
