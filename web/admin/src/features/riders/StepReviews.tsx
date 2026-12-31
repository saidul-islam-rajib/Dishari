import { useQuery } from "@tanstack/react-query";
import { callEvidence, readEvidence } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { type Column, Moment, Table } from "@/shared/ui/basics.tsx";
import { Actions } from "@/shared/ui/layout.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import { RiderLink } from "./RiderTable.tsx";
import { ridersKey, ridersPath, type StepReview, shortId } from "./riders.ts";

const path = `${ridersPath}/step-reviews`;

export function StepReviews() {
  const { write } = useTexts();
  const change = useChange(ridersKey);
  const reviews = useQuery({
    queryKey: [...ridersKey, "reviews"],
    queryFn: () => readEvidence<StepReview[]>(path),
  });
  const decide = (id: string, lift: boolean) => (reason: string) =>
    change(() => callEvidence("POST", `${path}/decide`, { id, lift, reason }));
  const columns: Column<StepReview>[] = [
    { title: "dashboard.rider", show: ({ step }) => <RiderLink id={step.accountId} /> },
    { title: "dashboard.step", show: ({ step }) => write(`dashboard.step.${step.kind}`) },
    { title: "dashboard.reason", show: ({ step }) => step.reason },
    { title: "dashboard.question", show: ({ step }) => step.question },
    { title: "dashboard.asked_at", show: ({ step }) => step.askedAt && <Moment at={step.askedAt} /> },
    {
      title: "dashboard.actions",
      show: ({ step, mayDecide }) =>
        mayDecide ? (
          <Actions>
            <ReasonButton
              text="dashboard.keep_step"
              title={write("dashboard.keep_step_named", { id: shortId(step.accountId) })}
              help="dashboard.answer_help"
              send={decide(step.id, false)}
            />
            <ReasonButton
              text="dashboard.lift_step"
              title={write("dashboard.lift_step_named", { id: shortId(step.accountId) })}
              help="dashboard.answer_help"
              send={decide(step.id, true)}
            />
          </Actions>
        ) : (
          write("misuse.same_person")
        ),
    },
  ];

  return (
    <>
      <h2>{write("dashboard.step_reviews")}</h2>
      <Loaded query={reviews}>
        {(rows) => (
          <Table
            label={write("dashboard.step_reviews")}
            rows={rows}
            columns={columns}
            keyOf={({ step }) => step.id}
            empty="dashboard.nothing_waits"
          />
        )}
      </Loaded>
    </>
  );
}
