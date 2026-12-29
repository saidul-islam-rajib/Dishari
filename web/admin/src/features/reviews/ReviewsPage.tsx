import { type ReactNode, useCallback, useEffect, useMemo, useRef, useState } from "react";
import { DangerFields, readDanger } from "@/features/map/DangerFields.tsx";
import { type KnownType, useDangerTexts, useKnownTypes } from "@/features/map/dangers.ts";
import { Panel } from "@/features/map/Panel.tsx";
import { showPins, usePins } from "@/features/map/pins.ts";
import { Reporters } from "@/features/riders/Reporters.tsx";
import { findProblems } from "@/shared/api.ts";
import { MapView } from "@/shared/map/MapView.tsx";
import { callEvidence } from "@/shared/session.ts";
import { type TextKey, useTexts } from "@/shared/texts.ts";
import { Button, Dialog, Loaded, Moment, Notice, Page, Problems } from "@/shared/ui/basics.tsx";
import { Field, Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { ReportFiles } from "./ReportFiles.tsx";
import {
  type Decision,
  decided,
  type FraudSign,
  keepEvery,
  notHeld,
  type Report,
  type ReviewKind,
  type ReviewTurn,
  reviewsPath,
} from "./reviews.ts";

interface Done {
  report: Report;
  decision: Decision;
}

export function ReviewsPage() {
  const { write } = useTexts();
  const types = useKnownTypes();

  return (
    <Page title={write("dashboard.reviews")}>
      <p className="help">{write("dashboard.reviews_help")}</p>
      <Loaded query={types}>{(known) => <Reviews types={known} />}</Loaded>
    </Page>
  );
}

const isLost = (problem: unknown) => findProblems(problem).some(({ code }) => code === notHeld);

function useReview() {
  const [turn, setTurn] = useState<ReviewTurn>();
  const [error, setError] = useState<unknown>();
  const [isTaking, setIsTaking] = useState(false);
  const held = useRef<string>(undefined);

  const show = useCallback((next: ReviewTurn | undefined) => {
    held.current = next?.item?.report.id;
    setTurn(next);
  }, []);

  const take = useCallback(async () => {
    setIsTaking(true);
    setError(undefined);

    try {
      show(await callEvidence<ReviewTurn>("POST", `${reviewsPath}/take`, {}));
    } catch (problem) {
      show(undefined);
      setError(problem);
    } finally {
      setIsTaking(false);
    }
  }, [show]);

  const lose = useCallback(
    (id: string, problem: unknown) => {
      if (held.current === id) {
        show(undefined);
        setError(problem);
      }
    },
    [show],
  );

  const giveBack = useCallback(async () => {
    const id = held.current;
    show(undefined);

    if (id) {
      await callEvidence("POST", `${reviewsPath}/give-back`, { id }).catch(() => undefined);
    }
  }, [show]);

  const id = turn?.item?.report.id;

  useEffect(() => {
    if (!id) {
      return;
    }

    const timer = setInterval(async () => {
      try {
        await callEvidence("POST", `${reviewsPath}/keep`, { id });
      } catch (problem) {
        if (isLost(problem)) {
          lose(id, problem);
        }
      }
    }, keepEvery);
    return () => clearInterval(timer);
  }, [id, lose]);

  useEffect(
    () => () => {
      if (held.current) {
        void callEvidence("POST", `${reviewsPath}/give-back`, { id: held.current }).catch(() => undefined);
      }
    },
    [],
  );

  return { turn, error, isTaking, take, giveBack, lose };
}

function Reviews({ types }: { types: KnownType[] }) {
  const { write } = useTexts();
  const { turn, error, isTaking, take, giveBack, lose } = useReview();
  const [done, setDone] = useState<Done>();
  const report = turn?.item?.report;
  const state = turn ? "dashboard.reviews_none" : error ? "dashboard.review_stopped" : undefined;

  async function finish(next: Done) {
    setDone(next);
    await take();
  }

  async function reopen() {
    setDone(undefined);
    await giveBack();
    await take();
  }

  return (
    <>
      {done && <LastDecision key={done.report.id} done={done} types={types} onUndone={reopen} />}
      <Problems error={error} />
      {turn?.item && report ? (
        <>
          <p className="help">{write("dashboard.reviews_waiting", { count: turn.waiting })}</p>
          <Review
            key={report.id}
            report={report}
            joined={turn.item.joined}
            support={turn.item.support}
            signs={turn.item.signs}
            types={types}
            onDone={finish}
            onGiveBack={giveBack}
            onLost={lose}
          />
        </>
      ) : (
        <NextReport key={state} title={state}>
          <Button onClick={take} isBusy={isTaking}>
            {write("dashboard.take_review")}
          </Button>
        </NextReport>
      )}
    </>
  );
}

function NextReport({ title, children }: { title: TextKey | undefined; children: ReactNode }) {
  const { write } = useTexts();
  return title ? <Panel title={write(title)}>{children}</Panel> : children;
}

function LastDecision({ done, types, onUndone }: { done: Done; types: KnownType[]; onUndone: () => void }) {
  const { write } = useTexts();
  const { nameDanger } = useDangerTexts(types);
  const [isUndoing, setIsUndoing] = useState(false);
  const { type, place, id } = done.report;
  const name = nameDanger(type, place.latitude, place.longitude);

  async function undo({ reason }: FormValues) {
    await callEvidence("POST", `${reviewsPath}/undo`, { id, number: done.decision.number, reason });
    onUndone();
  }

  return (
    <Notice tone="good">
      <p>{write(decided[done.decision.kind], { name })}</p>
      <Button look="plain" onClick={() => setIsUndoing(true)}>
        {write("dashboard.undo_decision")}
      </Button>
      {isUndoing && (
        <Dialog title={write("dashboard.undo_decision")} onClose={() => setIsUndoing(false)}>
          <Form action="dashboard.undo" send={undo} onCancel={() => setIsUndoing(false)}>
            <p>{write("dashboard.undo_decision_help")}</p>
            <ReasonField />
          </Form>
        </Dialog>
      )}
    </Notice>
  );
}

function JoinedReports({ reports }: { reports: Report[] }) {
  const { write } = useTexts();

  if (reports.length === 0) {
    return null;
  }

  return (
    <section aria-label={write("dashboard.joined_reports", { count: reports.length })}>
      <h3>{write("dashboard.joined_reports", { count: reports.length })}</h3>
      {reports.map(({ id, seenAt, note, files }) => (
        <article key={id}>
          <p>
            <Moment at={seenAt} /> {note}
          </p>
          <ReportFiles files={files} />
        </article>
      ))}
    </section>
  );
}

interface ReviewProps {
  report: Report;
  joined: Report[];
  support: { riders: number; trips: number };
  signs: FraudSign[];
  types: KnownType[];
  onDone: (done: Done) => Promise<void>;
  onGiveBack: () => void;
  onLost: (id: string, problem: unknown) => void;
}

function Review({ report, joined, support, signs, types, onDone, onGiveBack, onLost }: ReviewProps) {
  const { write } = useTexts();
  const { nameType, nameDanger, nameDirection } = useDangerTexts(types);
  const pins = usePins([
    {
      latitude: String(report.place.latitude),
      longitude: String(report.place.longitude),
      direction: report.direction === null ? "" : String(report.direction),
      isBothDirections: false,
    },
  ]);
  const [chosen, setChosen] = useState(report.type);
  const [refusing, setRefusing] = useState<Exclude<ReviewKind, "Approve">>();
  const points = useMemo(() => showPins(pins.pins, write("dashboard.chosen_place")), [pins.pins, write]);
  const { type, place, accuracyMetres, note } = report;

  async function decide(kind: ReviewKind, reason: string | undefined, hole: unknown = null) {
    let decision: Decision;

    try {
      decision = await callEvidence<Decision>("POST", `${reviewsPath}/decide`, {
        id: report.id,
        kind,
        hole,
        reason: reason || null,
      });
    } catch (problem) {
      if (isLost(problem)) {
        onLost(report.id, problem);
        return;
      }

      throw problem;
    }

    await onDone({ report, decision });
  }

  return (
    <Panel title={nameDanger(type, place.latitude, place.longitude)}>
      <dl className="facts">
        <div>
          <dt>{write("dashboard.danger_type")}</dt>
          <dd>{nameType(type)}</dd>
        </div>
        <div>
          <dt>{write("dashboard.seen_at")}</dt>
          <dd>
            <Moment at={report.seenAt} />
          </dd>
        </div>
        <div>
          <dt>{write("dashboard.direction")}</dt>
          <dd>
            {report.direction === null ? write("dashboard.fact_empty") : nameDirection(report.direction)}
          </dd>
        </div>
        <div>
          <dt>{write("dashboard.accuracy")}</dt>
          <dd>
            {accuracyMetres === null
              ? write("dashboard.chosen_on_map")
              : write("dashboard.metres", { metres: Math.round(accuracyMetres) })}
          </dd>
        </div>
        <div>
          <dt>{write("dashboard.reported_by")}</dt>
          <dd>{write("dashboard.riders_and_trips", support)}</dd>
        </div>
        {signs.length > 0 && (
          <div>
            <dt>{write("dashboard.signs")}</dt>
            <dd>
              <ul>
                {signs.map((sign) => (
                  <li key={sign}>{write(`dashboard.sign.${sign}`)}</li>
                ))}
              </ul>
            </dd>
          </div>
        )}
        {note && (
          <div>
            <dt>{write("dashboard.note")}</dt>
            <dd>{note}</dd>
          </div>
        )}
      </dl>
      <Reporters report={report.id} />
      <ReportFiles files={report.files} />
      <JoinedReports reports={joined} />
      <MapView points={points} start={place} onPlace={pins.moveActive} />
      {refusing ? (
        <Form
          key={refusing}
          action={refusing === "Reject" ? "dashboard.reject_report" : "dashboard.cant_tell"}
          send={({ reason }) => decide(refusing, reason)}
          onCancel={() => setRefusing(undefined)}
        >
          <ReasonField />
        </Form>
      ) : (
        <>
          <div className="actions">
            <Button look="plain" onClick={() => setRefusing("Reject")}>
              {write("dashboard.reject_report")}
            </Button>
            <Button look="plain" onClick={() => setRefusing("CantTell")}>
              {write("dashboard.cant_tell")}
            </Button>
            <Button look="plain" onClick={onGiveBack}>
              {write("dashboard.give_back")}
            </Button>
          </div>
          <h3>{write("dashboard.approve_title")}</h3>
          <Form
            action="dashboard.approve_report"
            send={(given) =>
              decide("Approve", given.reason, {
                ...readDanger(given, types, chosen, pins.pins[0]),
                source: "Rider",
              })
            }
          >
            <DangerFields
              types={types}
              chosen={chosen}
              onChoose={setChosen}
              details={{ height: report.height }}
              pins={pins}
            />
            <Field name="reason" label={write("dashboard.reason_optional")} isLong />
          </Form>
        </>
      )}
    </Panel>
  );
}
