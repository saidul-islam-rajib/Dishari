import { useState } from "react";
import { useDangerTexts } from "@/features/map/dangers.ts";
import { MapView } from "@/shared/map/MapView.tsx";
import { callSupport } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, CopyButton, Moment, Notice, Problems, Since } from "@/shared/ui/basics.tsx";
import { Field, Form, type FormValues } from "@/shared/ui/form.tsx";
import { Actions, Badge, CallLink, Facts, Group, OutsideLink, ReadOut, Steps } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import { useOwnId } from "@/shared/useWatched.ts";
import {
  type AlertForTeam,
  type AlertStepKind,
  alertResults,
  alertsKey,
  alertsPath,
  useAlert,
} from "./alerts.ts";
import { SafetyNote } from "./SafetyNote.tsx";

export function AlertDetails({ id }: { id: string }) {
  return <Loaded query={useAlert(id)}>{(found) => <Details found={found} />}</Loaded>;
}

function Details({ found }: { found: AlertForTeam }) {
  const { write } = useTexts();
  const { namePlace } = useDangerTexts();
  const ownId = useOwnId();
  const change = useChange(alertsKey);
  const [error, setError] = useState<unknown>();
  const { alert, place } = found;
  const isOpen = alert.state === "Open";
  const spoken = place
    ? [place.words, namePlace(place.latitude, place.longitude)].filter(Boolean).join(". ")
    : write("dashboard.no_place_known");
  const isOwn = isOpen && alert.takenBy === ownId;

  const send = (step: string, body: object) =>
    change(() => callSupport("POST", `${alertsPath}/${step}`, { id: alert.id, ...body })).then(
      () => setError(undefined),
      setError,
    );

  return (
    <>
      {alert.isPractice && <Notice tone="warn">{write("dashboard.practice_help")}</Notice>}
      {alert.source === "Secret" && <Notice tone="bad">{write("dashboard.do_not_ring_help")}</Notice>}
      {found.question && <SafetyNote question={found.question} />}
      <Problems error={error} />
      {isOpen && (
        <Badge tone="bad" icon="clock">
          <Since at={alert.raisedAt} text="dashboard.open_for" />
        </Badge>
      )}
      <ReadOut title={write("dashboard.read_out", { number: found.emergencyNumber })} words={spoken}>
        {isOwn && <EmergencyCall found={found} onCall={() => send("call", { kind: "CalledEmergency" })} />}
        {place && <CopyButton text={spoken} label="dashboard.copy_place" done="dashboard.place_copied" />}
      </ReadOut>
      {found.mapLink && <OutsideLink to={found.mapLink}>{write("dashboard.open_in_map")}</OutsideLink>}
      {isOpen && !isOwn && (
        <Actions>
          <Button icon="siren" onClick={() => send("take", { takesOver: alert.takenBy !== null })}>
            {write(alert.takenBy === null ? "dashboard.take_alert" : "dashboard.take_over")}
          </Button>
        </Actions>
      )}
      {isOwn && <Calls found={found} onCall={(kind, contactId) => send("call", { kind, contactId })} />}
      <AlertSteps found={found} ownId={ownId} />
      <Facts
        facts={[
          { title: "dashboard.raised_at", value: <Moment at={alert.raisedAt} isExact /> },
          { title: "dashboard.received_at", value: <Moment at={alert.receivedAt} isExact /> },
          ...(place
            ? [
                {
                  title: "dashboard.accuracy" as const,
                  value: write("dashboard.metres", { metres: Math.round(place.accuracyMetres) }),
                },
                { title: "dashboard.place_from" as const, value: <Moment at={place.at} isExact /> },
              ]
            : []),
        ]}
      />
      {place && (
        <MapView
          start={place}
          points={[
            {
              id: alert.id,
              latitude: place.latitude,
              longitude: place.longitude,
              title: write("dashboard.place"),
              look: "pin",
            },
          ]}
        />
      )}
      {found.note && <Group title={write("dashboard.note")}>{found.note}</Group>}
      {isOwn && <CloseForm id={alert.id} />}
    </>
  );
}

interface CallsProps {
  found: AlertForTeam;
  onCall: (kind: AlertStepKind, contactId?: string) => void;
}

function Calls({ found, onCall }: CallsProps) {
  const { write } = useTexts();
  const { number } = found;
  const contacts = [...found.contacts].sort(
    (one, other) => Number(other.state === "Failed") - Number(one.state === "Failed"),
  );

  return (
    <Group title={write("dashboard.calls")} help={write("dashboard.calls_help")}>
      <Actions>
        {number && found.alert.source !== "Secret" && (
          <CallLink number={number} onCall={() => onCall("CalledRider")}>
            {write("dashboard.call_rider", { number })}
          </CallLink>
        )}
        {contacts.map(
          (contact) =>
            contact.number && (
              <CallLink
                key={contact.id}
                number={contact.number}
                isUnreached={contact.state === "Failed"}
                onCall={() => onCall("CalledContact", contact.id)}
              >
                {write("dashboard.call_contact", {
                  name: contact.name,
                  number: contact.number,
                  state: write(`dashboard.contact_state.${contact.state}`),
                })}
              </CallLink>
            ),
        )}
      </Actions>
    </Group>
  );
}

function EmergencyCall({ found, onCall }: { found: AlertForTeam; onCall: () => void }) {
  const { write } = useTexts();
  const { emergencyNumber } = found;

  return found.alert.isPractice ? (
    <Button look="danger" icon="phone" onClick={onCall}>
      {write("dashboard.practise_call", { number: emergencyNumber })}
    </Button>
  ) : (
    <CallLink number={emergencyNumber} onCall={onCall} isDangerous>
      {write("dashboard.call_emergency", { number: emergencyNumber })}
    </CallLink>
  );
}

function AlertSteps({ found, ownId }: { found: AlertForTeam; ownId: string | undefined }) {
  const { write } = useTexts();
  const nameOf = (by: string) => write(by === ownId ? "dashboard.you" : "dashboard.another_member");

  return (
    found.steps.length > 0 && (
      <Group title={write("dashboard.alert_steps")}>
        <Steps>
          {found.steps.map((step) => (
            <li key={`${step.kind}-${step.at}`}>
              <Moment at={step.at} isExact />{" "}
              {write(`dashboard.alert_step.${step.kind}`, {
                who: step.by ? nameOf(step.by) : "",
                contact: step.contact ?? "",
              })}
            </li>
          ))}
        </Steps>
      </Group>
    )
  );
}

function CloseForm({ id }: { id: string }) {
  const { write } = useTexts();
  const change = useChange(alertsKey);
  const close = ({ result, note }: FormValues) =>
    change(() => callSupport("POST", `${alertsPath}/close`, { id, result, note }));

  return (
    <Group title={write("dashboard.close_alert")}>
      <Form action="dashboard.close_alert" send={close}>
        <Field
          name="result"
          label={write("dashboard.how_it_ended")}
          choices={alertResults.map((value) => ({
            value,
            label: write(`dashboard.alert_result.${value}`),
          }))}
        />
        <Field name="note" label={write("dashboard.note")} help={write("dashboard.note_help")} isLong />
      </Form>
    </Group>
  );
}
