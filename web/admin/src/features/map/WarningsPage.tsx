import { useTexts } from "@/shared/texts.ts";
import { Page } from "@/shared/ui/basics.tsx";
import { Group } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { ConditionCards } from "./ConditionCards.tsx";
import { DangerTypeCards } from "./DangerTypeCards.tsx";
import { useConditions, useDangerTypes } from "./dangers.ts";

export function WarningsPage() {
  const { write } = useTexts();
  const conditions = useConditions();
  const types = useDangerTypes();

  return (
    <Page title={write("dashboard.warnings")} help={write("dashboard.warnings_help")}>
      <Group title={write("dashboard.conditions")}>
        <Loaded query={conditions}>{(known) => <ConditionCards conditions={known} />}</Loaded>
      </Group>
      <Group title={write("dashboard.danger_types")}>
        <Loaded query={types}>{(known) => <DangerTypeCards types={known} />}</Loaded>
      </Group>
    </Page>
  );
}
