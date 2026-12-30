import { useState } from "react";
import { ApiError, addValues, explain } from "@/shared/api.ts";
import { callEvidence, readEvidence, sendEvidenceFile } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Moment, Notice, Page } from "@/shared/ui/basics.tsx";
import { FilePicker, type FormValues } from "@/shared/ui/form.tsx";
import { Actions, Badge, Card, Empty, Facts, Group } from "@/shared/ui/layout.tsx";
import { Paged, usePaged } from "@/shared/ui/paged.tsx";
import { ReasonButton } from "@/shared/ui/ReasonButton.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import {
  type LiveModel,
  type Model,
  modelsKey,
  modelsPath,
  packageKinds,
  useLiveModel,
  useNames,
  useNumbers,
} from "./models.ts";
import { Scores } from "./Scores.tsx";

const notSent = 0;
const packageField = "package";

export function ModelsPage() {
  const { write } = useTexts();
  const live = useLiveModel();
  const models = usePaged<Model>({
    queryKey: [...modelsKey, "list"],
    path: modelsPath,
    from: "before",
    idOf: ({ number }) => String(number),
    load: readEvidence,
  });

  return (
    <Page title={write("dashboard.models")} help={write("dashboard.models_help")} actions={<BringIn />}>
      <Loaded query={live}>
        {(shown) => (
          <>
            <Live live={shown} />
            <Group title={write("dashboard.all_models")}>
              <Paged query={models}>
                {(rows) =>
                  rows.length === 0 ? (
                    <Empty>{write("dashboard.no_models")}</Empty>
                  ) : (
                    rows.map((model) => <ModelCard key={model.number} model={model} live={shown} />)
                  )
                }
              </Paged>
            </Group>
          </>
        )}
      </Loaded>
    </Page>
  );
}

function BringIn() {
  const { write } = useTexts();
  const change = useChange(modelsKey);
  const send = async (reason: string, _: FormValues, data: FormData) => {
    const file = data.get(packageField);

    if (!(file instanceof File) || file.size === 0) {
      throw new ApiError(notSent, [{ code: "models.unreadable", field: packageField }]);
    }

    await change(() => sendEvidenceFile<Model>(addValues(modelsPath, { reason }), file));
  };

  return (
    <ReasonButton text="dashboard.bring_in_model" title={write("dashboard.bring_in_model")} send={send}>
      <FilePicker
        name={packageField}
        label={write("dashboard.model_package")}
        help={write("dashboard.model_package_help")}
        accept={packageKinds}
      />
    </ReasonButton>
  );
}

function Live({ live }: { live: LiveModel }) {
  const { write } = useTexts();
  const change = useChange(modelsKey);
  const send = (step: string) => (reason: string) =>
    change(() => callEvidence("POST", `${modelsPath}/${step}`, { instead: live.number, reason }));

  return (
    <Card title={write("dashboard.live_model")}>
      {live.number === null ? (
        <Empty>{write("dashboard.no_live_model")}</Empty>
      ) : (
        <Badge tone="good" icon="brain">
          {write("dashboard.model_number", { number: live.number })}
        </Badge>
      )}
      <Actions>
        {live.canReturn && live.before !== null && (
          <ReasonButton
            text="dashboard.return_model"
            title={write("dashboard.return_model_named", { number: live.before })}
            help="dashboard.put_live_help"
            send={send("return")}
          />
        )}
        {live.number !== null && (
          <ReasonButton
            text="dashboard.stop_model"
            title={write("dashboard.stop_model")}
            help="dashboard.stop_model_help"
            isDangerous
            send={send("stop")}
          />
        )}
      </Actions>
    </Card>
  );
}

function ModelCard({ model, live }: { model: Model; live: LiveModel }) {
  const { write } = useTexts();
  const { showScore, showTime } = useNumbers();
  const nameOf = useNames();
  const change = useChange(modelsKey);
  const [isOpen, setIsOpen] = useState(false);
  const { number, facts, faults, broughtAt } = model;
  const isLive = live.number === number;
  const putLive = (reason: string) =>
    change(() => callEvidence("POST", `${modelsPath}/live`, { number, instead: live.number, reason }));

  return (
    <Card title={write("dashboard.model_number", { number })}>
      {isLive && <Badge tone="good">{write("dashboard.live_now")}</Badge>}
      <Facts
        facts={[
          { title: "dashboard.name", value: facts.name },
          { title: "dashboard.total_score", value: showScore(facts.scores.total) },
          { title: "dashboard.holes_found", value: showScore(facts.scores.all.found) },
          { title: "dashboard.warnings_right", value: showScore(facts.scores.all.right) },
          { title: "dashboard.time_a_picture", value: showTime(facts.seconds) },
          {
            title: "dashboard.trained_with",
            value: write("dashboard.set_number", { number: facts.set.number }),
          },
          { title: "dashboard.brought_at", value: <Moment at={broughtAt} /> },
          { title: "dashboard.model_licence", value: facts.licence },
        ]}
      />
      {!isLive && faults.length > 0 && (
        <Notice tone="warn">
          <strong>{write("dashboard.cannot_go_live")}</strong>
          {faults.map(({ code, condition }) => (
            <p key={`${code} ${condition}`}>
              {explain({ code, details: { condition: condition && nameOf(condition) } }, write)}
            </p>
          ))}
        </Notice>
      )}
      <Actions>
        {!isLive && faults.length === 0 && (
          <ReasonButton
            text="dashboard.put_live"
            title={write("dashboard.put_live_named", { number })}
            help="dashboard.put_live_help"
            send={putLive}
          />
        )}
        <Button
          look="plain"
          aria-expanded={isOpen}
          aria-label={write(isOpen ? "dashboard.hide_scores_named" : "dashboard.show_scores_named", {
            number,
          })}
          onClick={() => setIsOpen(!isOpen)}
        >
          {write(isOpen ? "dashboard.hide_scores" : "dashboard.show_scores")}
        </Button>
      </Actions>
      {isOpen && <Scores facts={facts} />}
    </Card>
  );
}
