import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { Link } from "react-router";
import { type KnownType, useDangerTexts, useKnownTypes } from "@/features/map/dangers.ts";
import { ReportFiles } from "@/features/reviews/ReportFiles.tsx";
import { addValues } from "@/shared/api.ts";
import { useIsAllowed } from "@/shared/permissions.ts";
import { callEvidence, readEvidence } from "@/shared/session.ts";
import { type TextKey, useTexts } from "@/shared/texts.ts";
import { Button, type Column, Loaded, Moment, Page, Table } from "@/shared/ui/basics.tsx";
import { Check, Field, type FormValues } from "@/shared/ui/form.tsx";
import { Paged, usePaged } from "@/shared/ui/paged.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { useChange } from "@/shared/useChange.ts";
import { Signs } from "./RiderTable.tsx";
import {
  type Rider,
  type RiderReport,
  reviewReports,
  ridersKey,
  ridersPath,
  type Step,
  type StepKind,
  type StepList,
  scopes,
  shortId,
  stepKinds,
} from "./riders.ts";

function nameState(isInForce: boolean, isLifted: boolean): TextKey {
  if (isLifted) {
    return "dashboard.step_lifted";
  }

  return isInForce ? "dashboard.step_in_force" : "dashboard.step_over";
}

const timed: StepKind[] = ["UploadLimit", "Suspension"];

export function RiderDetails({ id }: { id: string }) {
  const { write } = useTexts();
  const rider = useQuery({
    queryKey: [...ridersKey, id],
    queryFn: () => readEvidence<Rider>(`${ridersPath}/${id}`),
  });

  return (
    <Page title={write("dashboard.rider_named", { id: shortId(id) })}>
      <p className="actions">
        <Link to="/riders">{write("dashboard.riders_all")}</Link>
        <Link to={addValues("/audit", { target: id })}>{write("dashboard.audit")}</Link>
      </p>
      <Loaded query={rider}>
        {(known) => (
          <>
            <Facts rider={known} />
            <Steps id={id} />
            <Reports id={id} />
          </>
        )}
      </Loaded>
    </Page>
  );
}

function Facts({ rider }: { rider: Rider }) {
  const { write } = useTexts();
  const change = useChange(ridersKey);
  const { accountId, trusted, trust, approved, rejected, signs, lockedFiles } = rider;
  const text = trusted ? "dashboard.stop_trusting" : "dashboard.make_trusted";

  return (
    <>
      <dl className="facts">
        <div>
          <dt>{write("dashboard.trust")}</dt>
          <dd>{trust}</dd>
        </div>
        <div>
          <dt>{write("dashboard.trusted")}</dt>
          <dd>{write(trusted ? "dashboard.yes" : "dashboard.no")}</dd>
        </div>
        <div>
          <dt>{write("dashboard.reports_decided")}</dt>
          <dd>{write("dashboard.approved_and_rejected", { approved, rejected })}</dd>
        </div>
        <div>
          <dt>{write("dashboard.locked_files")}</dt>
          <dd>{lockedFiles}</dd>
        </div>
        {signs.length > 0 && (
          <div>
            <dt>{write("dashboard.signs")}</dt>
            <dd>
              <Signs signs={signs} />
            </dd>
          </div>
        )}
      </dl>
      <div className="actions">
        <ReasonButton
          key={text}
          text={text}
          title={write(text)}
          help={trusted ? "dashboard.stop_trusting_help" : "dashboard.make_trusted_help"}
          send={(reason) =>
            change(() =>
              callEvidence("POST", `${ridersPath}/trust`, { accountId, trusted: !trusted, reason }),
            )
          }
        />
      </div>
    </>
  );
}

function Steps({ id }: { id: string }) {
  const { write } = useTexts();
  const change = useChange(ridersKey);
  const steps = useQuery({
    queryKey: [...ridersKey, id, "steps"],
    queryFn: () => readEvidence<StepList>(`${ridersPath}/${id}/steps`),
  });
  const columns: Column<Step>[] = [
    { title: "dashboard.when", show: ({ givenAt }) => <Moment at={givenAt} /> },
    {
      title: "dashboard.step",
      show: ({ kind, scope }) =>
        kind === "Suspension"
          ? `${write("dashboard.step.Suspension")} (${write(`dashboard.scope.${scope}`)})`
          : write(`dashboard.step.${kind}`),
    },
    { title: "dashboard.reason", show: ({ reason }) => reason },
    {
      title: "dashboard.state",
      show: ({ inForce, liftedAt }) => write(nameState(inForce, liftedAt !== null)),
    },
    { title: "dashboard.ends_at", show: ({ endsAt }) => endsAt && <Moment at={endsAt} /> },
    { title: "dashboard.answer", show: ({ reply, liftReason }) => reply ?? liftReason },
    {
      title: "dashboard.actions",
      show: ({ id: step, kind, inForce }) =>
        inForce && (
          <ReasonButton
            text="dashboard.lift_step"
            title={write("dashboard.lift_kind", { kind: write(`dashboard.step.${kind}`) })}
            help="dashboard.answer_help"
            send={(reason) =>
              change(() => callEvidence("POST", `${ridersPath}/steps/lift`, { id: step, reason }))
            }
          />
        ),
    },
  ];

  return (
    <>
      <h2>{write("dashboard.steps")}</h2>
      <Loaded query={steps}>
        {({ steps: given, next }) => (
          <>
            {next && <TakeStep key={`${given.length} ${next}`} id={id} next={next} />}
            <Table
              label={write("dashboard.steps")}
              rows={given}
              columns={columns}
              keyOf={(step) => step.id}
              empty="dashboard.no_steps"
            />
          </>
        )}
      </Loaded>
    </>
  );
}

function TakeStep({ id, next }: { id: string; next: StepKind }) {
  const { write } = useTexts();
  const change = useChange(ridersKey);
  const [kind, setKind] = useState<string>(next);
  const isTimed = timed.some((known) => known === kind);

  const send = (reason: string, { hours, scope, verySerious }: FormValues) =>
    change(() =>
      callEvidence("POST", `${ridersPath}/steps`, {
        accountId: id,
        kind,
        scope: scope ?? scopes[0],
        hours: hours ? Number(hours) : null,
        verySerious: verySerious === "true",
        reason,
      }),
    );

  return (
    <div className="actions">
      <ReasonButton
        text="dashboard.take_step"
        title={write("dashboard.take_step")}
        help="dashboard.take_step_help"
        isDangerous
        send={send}
      >
        <Field
          name="kind"
          label={write("dashboard.step")}
          help={write("dashboard.next_step", { step: write(`dashboard.step.${next}`) })}
          value={kind}
          onChange={setKind}
          choices={stepKinds.map((value) => ({ value, label: write(`dashboard.step.${value}`) }))}
        />
        {kind === "Suspension" && (
          <Field
            name="scope"
            label={write("dashboard.scope")}
            choices={scopes.map((value) => ({ value, label: write(`dashboard.scope.${value}`) }))}
          />
        )}
        {isTimed && (
          <Field
            name="hours"
            type="number"
            step={1}
            label={write("dashboard.hours")}
            help={write("dashboard.hours_help")}
          />
        )}
        <Check
          name="verySerious"
          label={write("dashboard.very_serious")}
          help={write("dashboard.very_serious_help")}
        />
      </ReasonButton>
    </div>
  );
}

function Reports({ id }: { id: string }) {
  const { write } = useTexts();
  const types = useKnownTypes();
  const reports = usePaged<RiderReport>({
    queryKey: [...ridersKey, id, "reports"],
    path: `${ridersPath}/${id}/reports`,
    from: "after",
    idOf: (report) => report.id,
    load: readEvidence,
  });

  return (
    <>
      <h2>{write("dashboard.reports")}</h2>
      <Loaded query={types}>
        {(known) => <Paged query={reports}>{(rows) => <ReportTable reports={rows} types={known} />}</Paged>}
      </Loaded>
    </>
  );
}

function ReportTable({ reports, types }: { reports: RiderReport[]; types: KnownType[] }) {
  const { write } = useTexts();
  const { nameDanger } = useDangerTexts(types);
  const mayOpen = useIsAllowed(reviewReports);
  const columns: Column<RiderReport>[] = [
    {
      title: "dashboard.danger_type",
      show: ({ type, place }) => nameDanger(type, place.latitude, place.longitude),
    },
    { title: "dashboard.seen_at", show: ({ seenAt }) => <Moment at={seenAt} /> },
    { title: "dashboard.state", show: ({ state }) => write(`dashboard.report.${state}`) },
    { title: "dashboard.note", show: ({ note }) => note },
    {
      title: "dashboard.files",
      show: ({ files }) => (mayOpen && files.length > 0 ? <FilesOnAsking files={files} /> : files.length),
    },
  ];

  return (
    <Table
      label={write("dashboard.reports")}
      rows={reports}
      columns={columns}
      keyOf={(report) => report.id}
      empty="dashboard.no_reports"
    />
  );
}

function FilesOnAsking({ files }: Pick<RiderReport, "files">) {
  const { write } = useTexts();
  const [isOpen, setIsOpen] = useState(false);

  return isOpen ? (
    <ReportFiles files={files} />
  ) : (
    <Button look="plain" onClick={() => setIsOpen(true)}>
      {write("dashboard.open_files", { count: files.length })}
    </Button>
  );
}
