import { useState } from "react";
import { callSupport } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Moment, Problems } from "@/shared/ui/basics.tsx";
import { Field, Form, type FormValues } from "@/shared/ui/form.tsx";
import { Actions, CallLink, Facts, Group, Speech, Steps } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import { useOwnId } from "@/shared/useWatched.ts";
import { RideOfTicket } from "./RideOfTicket.tsx";
import { type TicketForTeam, type TicketMember, ticketsKey, ticketsPath, useTicket } from "./tickets.ts";

interface TicketDetailsProps {
  id: string;
  members: TicketMember[];
}

export function TicketDetails({ id, members }: TicketDetailsProps) {
  return <Loaded query={useTicket(id)}>{(found) => <Details found={found} members={members} />}</Loaded>;
}

function Details({ found, members }: { found: TicketForTeam; members: TicketMember[] }) {
  const { write } = useTexts();
  const ownId = useOwnId();
  const change = useChange(ticketsKey);
  const [error, setError] = useState<unknown>();
  const { ticket, phoneNumber } = found;
  const isActive = ticket.state !== "Closed";
  const isOwn = isActive && ticket.inCharge === ownId;

  const nameOf = (account: string | null) =>
    account === ownId
      ? write("dashboard.you")
      : (members.find(({ accountId }) => accountId === account)?.name ?? write("dashboard.another_member"));

  const send = (step: string, body: object = {}) =>
    change(() => callSupport("POST", `${ticketsPath}/${step}`, { id: ticket.id, ...body })).then(
      () => setError(undefined),
      setError,
    );

  return (
    <>
      <Problems error={error} />
      <Facts
        facts={[
          {
            title: "dashboard.ticket_in_charge",
            value: ticket.inCharge ? nameOf(ticket.inCharge) : write("dashboard.ticket_nobody"),
          },
          { title: "dashboard.ticket_asked", value: <Moment at={ticket.openedAt} /> },
          ...(ticket.answerBy
            ? [{ title: "dashboard.ticket_answer_by" as const, value: <Moment at={ticket.answerBy} /> }]
            : []),
        ]}
      />
      <Actions>
        {isActive && !isOwn && (
          <Button onClick={() => send("give", { to: ownId })}>{write("dashboard.ticket_take")}</Button>
        )}
        {isOwn && phoneNumber && (
          <CallLink number={phoneNumber} onCall={() => send("call")}>
            {write("dashboard.call_rider", { number: phoneNumber })}
          </CallLink>
        )}
        {isOwn && (
          <Button look="plain" icon="check" onClick={() => send("close")}>
            {write("dashboard.ticket_close")}
          </Button>
        )}
      </Actions>
      {ticket.tripId && isOwn && <RideOfTicket ride={found.ride} />}
      <Group title={write("dashboard.ticket_messages")}>
        {found.messages.map((message) => (
          <Speech
            key={message.id}
            isOwn={message.isFromTeam}
            by={
              message.isFromTeam
                ? (message.name ?? write("dashboard.another_member"))
                : write("dashboard.ticket_rider")
            }
            at={<Moment at={message.at} />}
          >
            {message.text}
          </Speech>
        ))}
      </Group>
      {isOwn && <AnswerForm id={ticket.id} />}
      {isActive && <GiveForm found={found} members={members} />}
      {found.steps.length > 0 && (
        <Group title={write("dashboard.ticket_steps")}>
          <Steps>
            {found.steps.map((step) => (
              <li key={`${step.kind}-${step.at}`}>
                <Moment at={step.at} />{" "}
                {write(`dashboard.ticket_step.${step.kind}`, {
                  who: step.isByRider ? write("dashboard.ticket_rider") : nameOf(step.by),
                  to: step.to ? nameOf(step.to) : write("dashboard.ticket_nobody"),
                })}
              </li>
            ))}
          </Steps>
        </Group>
      )}
    </>
  );
}

function AnswerForm({ id }: { id: string }) {
  const { write } = useTexts();
  const change = useChange(ticketsKey);
  const [messageId, setMessageId] = useState(() => crypto.randomUUID());

  async function answer({ text }: FormValues) {
    await change(() => callSupport("POST", `${ticketsPath}/answer`, { id, messageId, text }));
    setMessageId(crypto.randomUUID());
  }

  return (
    <Group title={write("dashboard.ticket_answer")}>
      <Form key={messageId} action="dashboard.ticket_send" send={answer}>
        <Field
          name="text"
          label={write("dashboard.ticket_answer")}
          help={write("dashboard.ticket_answer_help")}
          isLong
        />
      </Form>
    </Group>
  );
}

function GiveForm({ found: { ticket }, members }: { found: TicketForTeam; members: TicketMember[] }) {
  const { write } = useTexts();
  const change = useChange(ticketsKey);
  const others = members.filter(({ accountId }) => accountId !== ticket.inCharge);
  const give = ({ to }: FormValues) =>
    change(() => callSupport("POST", `${ticketsPath}/give`, { id: ticket.id, to }));

  return (
    others.length > 0 && (
      <Group title={write("dashboard.ticket_give")}>
        <Form action="dashboard.ticket_give" send={give}>
          <Field
            name="to"
            label={write("dashboard.ticket_give_to")}
            choices={others.map((member) => ({
              value: member.accountId,
              label: write(member.isOnDuty ? "dashboard.ticket_member_on_duty" : "dashboard.ticket_member", {
                name: member.name ?? write("dashboard.ticket_member_unnamed"),
                count: member.open,
              }),
            }))}
          />
        </Form>
      </Group>
    )
  );
}
