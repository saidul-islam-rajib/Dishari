import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { useIsAllowed } from "@/shared/permissions.ts";
import { callIdentity } from "@/shared/session.ts";
import { type TextKey, useTexts } from "@/shared/texts.ts";
import { Button, Moment, Notice, Problems, showDay } from "@/shared/ui/basics.tsx";
import { Chooser } from "@/shared/ui/form.tsx";
import { Icon } from "@/shared/ui/Icon.tsx";
import { vehicleIcon } from "@/shared/ui/icons.ts";
import {
  Actions,
  Badge,
  Card,
  Cards,
  Facts,
  Group,
  Help,
  RowCard,
  type ShownFact,
} from "@/shared/ui/layout.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { PaperCard } from "./PaperCard.tsx";
import {
  type PaperWords,
  papersKey,
  papersPath,
  personKey,
  ridersPath,
  stateTones,
  type TeamPerson,
  type TeamRider,
  type TeamVehicle,
  usePaperNames,
  type WorkState,
  workPhotosPath,
} from "./papers.ts";

const womanChoices = [
  { value: "", isWoman: null, label: "dashboard.woman_unknown" },
  { value: "yes", isWoman: true, label: "dashboard.woman_yes" },
  { value: "no", isWoman: false, label: "dashboard.woman_no" },
] as const satisfies { value: string; isWoman: boolean | null; label: TextKey }[];

export type Decide = (path: string, body: object) => Promise<void>;

export function PersonCheck({ accountId, words }: { accountId: string; words: PaperWords }) {
  const queries = useQueryClient();
  const person = useQuery({
    queryKey: personKey(accountId),
    queryFn: () => callIdentity<TeamPerson>("POST", `${papersPath}/open`, { accountId }),
    staleTime: Number.POSITIVE_INFINITY,
    gcTime: 0,
    refetchOnWindowFocus: false,
  });

  const decide: Decide = async (path, body) => {
    try {
      const changed = await callIdentity<TeamPerson>("POST", path, { accountId, ...body });
      queries.setQueryData(personKey(accountId), changed);
      void queries.invalidateQueries({
        queryKey: papersKey,
        predicate: ({ queryKey }) => queryKey[1] === "waiting",
      });
    } catch (error) {
      void queries.invalidateQueries({ queryKey: papersKey });
      throw error;
    }
  };

  return (
    <Loaded query={person}>{(shown) => <Checked person={shown} words={words} decide={decide} />}</Loaded>
  );
}

interface CheckedProps {
  person: TeamPerson;
  words: PaperWords;
  decide: Decide;
}

function Checked({ person, words, decide }: CheckedProps) {
  const { write } = useTexts();
  const { name, rider, papers, isWoman } = person;
  const [error, setError] = useState<unknown>();
  const vehicleOf = (id: string | null) =>
    rider?.vehicles.find(({ vehicle }) => vehicle.id === id)?.vehicle.plate;

  return (
    <Card title={name}>
      {rider ? <RiderFacts rider={rider} /> : <Help>{write("dashboard.papers_customer_help")}</Help>}
      <Problems error={error} />
      <Chooser
        label={write("dashboard.woman")}
        value={womanChoices.find((choice) => choice.isWoman === isWoman)?.value ?? ""}
        choices={womanChoices.map(({ value, label }) => ({ value, label: write(label) }))}
        onChoose={(value) =>
          decide(`${papersPath}/mark`, {
            isWoman: womanChoices.find((choice) => choice.value === value)?.isWoman ?? null,
          }).then(() => setError(undefined), setError)
        }
      />
      <Help>{write("dashboard.woman_help")}</Help>
      <Group title={write("dashboard.papers_sent")}>
        <Cards>
          {papers.map((paper) => (
            <PaperCard
              key={paper.id}
              paper={paper}
              plate={vehicleOf(paper.vehicleId)}
              words={words}
              decide={decide}
            />
          ))}
        </Cards>
      </Group>
      {rider && <Vehicles vehicles={rider.vehicles} />}
      {rider?.work && <WorkCheck name={name} work={rider.work} decide={decide} />}
      {rider && <RiderDecision name={name} rider={rider} decide={decide} />}
      <Help>{write("dashboard.papers_recorded")}</Help>
    </Card>
  );
}

function RiderFacts({ rider }: { rider: TeamRider }) {
  const { write } = useTexts();
  const facts: ShownFact[] = [
    {
      title: "dashboard.rider_state",
      value: <Badge tone={stateTones[rider.state]}>{write(`dashboard.rider_state.${rider.state}`)}</Badge>,
    },
    { title: "dashboard.city", value: rider.city },
    { title: "dashboard.papers_sent_at", value: rider.sentAt && <Moment at={rider.sentAt} /> },
    {
      title: "dashboard.lesson",
      value: write(rider.lessonPassedAt ? "dashboard.lesson_passed" : "dashboard.lesson_open"),
    },
    {
      title: "dashboard.good_until",
      value: rider.goodUntil ? showDay(rider.goodUntil, write) : write("dashboard.no_last_day"),
    },
    { title: "dashboard.invited_by", value: rider.invitedBy },
  ];

  return (
    <>
      <Facts facts={facts.filter(({ value }) => value)} />
      {rider.reason && (
        <Notice tone="warn">{write("dashboard.rider_reason", { reason: rider.reason })}</Notice>
      )}
    </>
  );
}

function Vehicles({ vehicles }: { vehicles: TeamVehicle[] }) {
  const { write } = useTexts();
  const { nameVehicle } = usePaperNames(undefined);

  return (
    <Group title={write("dashboard.vehicles")}>
      {vehicles.map(({ vehicle, othersWithPlate }) => (
        <RowCard
          key={vehicle.id}
          title={vehicle.plate}
          sign={<Icon name={vehicleIcon(vehicle.kind)} />}
          about={
            <p>
              {write("dashboard.vehicle_line", {
                kind: nameVehicle(vehicle.kind),
                brand: vehicle.brand,
                model: vehicle.model,
                color: vehicle.color,
                year: vehicle.year,
              })}
            </p>
          }
          state={
            <>
              {vehicle.isInUse && <Badge tone="info">{write("dashboard.vehicle_in_use")}</Badge>}
              {!vehicle.isOwn && <Badge tone="warn">{write("dashboard.vehicle_borrowed")}</Badge>}
              {othersWithPlate > 0 && (
                <Badge tone="bad" icon="triangle-alert">
                  {write("dashboard.others_with_plate", { count: othersWithPlate })}
                </Badge>
              )}
            </>
          }
        />
      ))}
    </Group>
  );
}

interface WorkCheckProps {
  name: string;
  work: WorkState;
  decide: Decide;
}

function WorkCheck({ name, work, decide }: WorkCheckProps) {
  const { write } = useTexts();
  const canDecide = useIsAllowed("riders.decide");
  const isOff = work.offReason !== null;
  const send = (isOn: boolean) => (reason: string) => decide(`${workPhotosPath}/switch`, { isOn, reason });

  return (
    <Group title={write("dashboard.work_photos")}>
      {isOff ? (
        <Notice tone="warn">{write("dashboard.work_off", { reason: work.offReason })}</Notice>
      ) : (
        <Facts
          facts={[
            { title: "dashboard.work_until", value: showDay(work.goodUntil, write) },
            { title: "dashboard.work_state", value: write(`dashboard.work_state.${work.state}`) },
          ]}
        />
      )}
      {canDecide && (
        <Actions>
          <ReasonButton
            text={isOff ? "dashboard.work_switch_on" : "dashboard.work_switch_off"}
            title={write(isOff ? "dashboard.work_switch_on_named" : "dashboard.work_switch_off_named", {
              name,
            })}
            help={isOff ? "dashboard.work_switch_on_help" : "dashboard.work_switch_off_help"}
            send={send(isOff)}
          />
        </Actions>
      )}
    </Group>
  );
}

interface RiderDecisionProps {
  name: string;
  rider: TeamRider;
  decide: Decide;
}

function RiderDecision({ name, rider, decide }: RiderDecisionProps) {
  const { write } = useTexts();
  const canDecide = useIsAllowed("riders.decide");
  const [error, setError] = useState<unknown>();
  const [isBusy, setIsBusy] = useState(false);
  const { state, canBeApproved } = rider;

  if (!canDecide) {
    return null;
  }

  async function approve() {
    setIsBusy(true);
    await decide(`${ridersPath}/approve`, {}).then(() => setError(undefined), setError);
    setIsBusy(false);
  }

  return (
    <>
      <Problems error={error} />
      {state === "Waiting" && !canBeApproved && <Help>{write("dashboard.rider_not_ready")}</Help>}
      <Actions>
        {state === "Waiting" && canBeApproved && (
          <Button icon="circle-check" isBusy={isBusy} onClick={approve}>
            {write("dashboard.rider_approve")}
          </Button>
        )}
        {state === "Waiting" && (
          <ReasonButton
            text="dashboard.rider_refuse"
            title={write("dashboard.rider_refuse_named", { name })}
            help="dashboard.rider_refuse_help"
            isDangerous
            send={(reason) => decide(`${ridersPath}/refuse`, { reason })}
          />
        )}
        {state === "Approved" && (
          <ReasonButton
            text="dashboard.rider_stop"
            title={write("dashboard.rider_stop_named", { name })}
            help="dashboard.rider_stop_help"
            isDangerous
            send={(reason) => decide(`${ridersPath}/stop`, { reason })}
          />
        )}
        {state === "Stopped" && (
          <ReasonButton
            text="dashboard.rider_resume"
            title={write("dashboard.rider_resume_named", { name })}
            send={(reason) => decide(`${ridersPath}/resume`, { reason })}
          />
        )}
      </Actions>
    </>
  );
}
