import { useTexts } from "@/shared/texts.ts";
import { Loaded, Page } from "@/shared/ui/basics.tsx";
import { ConditionCards } from "./ConditionCards.tsx";
import { DangerTypeCards } from "./DangerTypeCards.tsx";
import { useConditions, useDangerTypes } from "./dangers.ts";

export function WarningsPage() {
  const { write } = useTexts();
  const conditions = useConditions();
  const types = useDangerTypes();

  return (
    <Page title={write("dashboard.warnings")}>
      <section aria-label={write("dashboard.conditions")}>
        <h2>{write("dashboard.conditions")}</h2>
        <Loaded query={conditions}>{(known) => <ConditionCards conditions={known} />}</Loaded>
      </section>
      <section aria-label={write("dashboard.danger_types")} className="group">
        <h2>{write("dashboard.danger_types")}</h2>
        <Loaded query={types}>{(known) => <DangerTypeCards types={known} />}</Loaded>
      </section>
    </Page>
  );
}
