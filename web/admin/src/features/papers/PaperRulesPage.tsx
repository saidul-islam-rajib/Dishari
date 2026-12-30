import { useState } from "react";
import { useIsAllowed } from "@/shared/permissions.ts";
import { callIdentity } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Dialog, Page, showDay } from "@/shared/ui/basics.tsx";
import { Check, Field, Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { Icon } from "@/shared/ui/Icon.tsx";
import { paperIcon, vehicleIcon } from "@/shared/ui/icons.ts";
import { Actions, Badge, Card, Cards, Help, Inset, PlainList, SignRow } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import {
  type PaperRules,
  paperRulesKey,
  paperRulesPath,
  usePaperRules,
  type VehicleRule,
} from "./paperRules.ts";
import { type PaperKind, usePaperNames } from "./papers.ts";

export function PaperRulesPage() {
  const { write } = useTexts();
  const rules = usePaperRules();

  return (
    <Page title={write("dashboard.paper_rules")} help={write("dashboard.paper_rules_help")}>
      <Loaded query={rules}>
        {(found) => (
          <Cards>
            {found.vehicles.map((rule) => (
              <RuleCard key={rule.needs.vehicle} rule={rule} papers={found.papers} />
            ))}
          </Cards>
        )}
      </Loaded>
    </Page>
  );
}

interface RuleProps {
  rule: VehicleRule;
  papers: PaperKind[];
}

function RuleCard({ rule, papers }: RuleProps) {
  const { write } = useTexts();
  const { nameVehicle, namePaper } = usePaperNames({ papers });
  const canChange = useIsAllowed("paper_rules.change");
  const [isOpen, setIsOpen] = useState(false);
  const { vehicle, seats, isOffered, papers: needed } = rule.needs;
  const name = nameVehicle(vehicle);

  return (
    <Card title={name}>
      <Actions>
        <Icon name={vehicleIcon(vehicle)} />
        <Badge tone={isOffered ? "good" : "quiet"}>
          {write(isOffered ? "dashboard.vehicle_offered" : "dashboard.vehicle_not_offered")}
        </Badge>
        <Badge>{write("dashboard.vehicle_seats", { count: seats })}</Badge>
      </Actions>
      <PlainList>
        {needed.map(({ paper, from }) => (
          <SignRow key={paper} icon={paperIcon(paper)} text={namePaper(paper)}>
            {from && <Help>{write("dashboard.needed_from", { day: showDay(from, write) })}</Help>}
          </SignRow>
        ))}
      </PlainList>
      {canChange && (
        <Button
          look="plain"
          aria-label={write("dashboard.change_named", { target: name })}
          onClick={() => setIsOpen(true)}
        >
          {write("dashboard.change")}
        </Button>
      )}
      {isOpen && <EditRule rule={rule} papers={papers} name={name} onDone={() => setIsOpen(false)} />}
    </Card>
  );
}

interface EditRuleProps extends RuleProps {
  name: string;
  onDone: () => void;
}

function EditRule({ rule, papers, name, onDone }: EditRuleProps) {
  const { write } = useTexts();
  const { namePaper } = usePaperNames({ papers });
  const change = useChange(paperRulesKey);
  const { needs, version } = rule;
  const [days, setDays] = useState<Record<string, string>>(() =>
    Object.fromEntries(needs.papers.map(({ paper, from }) => [paper, from ?? ""])),
  );
  const choose = (paper: string, isNeeded: boolean) =>
    setDays(({ [paper]: _, ...others }) => (isNeeded ? { ...others, [paper]: "" } : others));

  async function save({ seats, isOffered, reason }: FormValues) {
    await change(() =>
      callIdentity<PaperRules>("POST", paperRulesPath, {
        vehicle: needs.vehicle,
        seats: Number(seats),
        isOffered: Boolean(isOffered),
        papers: papers
          .filter(({ key }) => key in days)
          .map(({ key }) => ({ paper: key, from: days[key] || null })),
        version,
        reason,
      }),
    );
    onDone();
  }

  return (
    <Dialog title={write("dashboard.change_named", { target: name })} onClose={onDone}>
      <Form action="dashboard.save" send={save} onCancel={onDone}>
        <Check
          name="isOffered"
          label={write("dashboard.vehicle_offered")}
          help={write("dashboard.vehicle_offered_help")}
          isChecked={needs.isOffered}
        />
        <Field
          name="seats"
          type="number"
          step={1}
          label={write("dashboard.seats")}
          help={write("dashboard.seats_help")}
          value={String(needs.seats)}
        />
        <Help>{write("dashboard.needed_papers_help")}</Help>
        {papers.map(({ key }) => (
          <Inset key={key}>
            <Check
              name={`needs-${key}`}
              label={namePaper(key)}
              isChecked={key in days}
              onChange={(isNeeded) => choose(key, isNeeded)}
            />
            {key in days && (
              <Field
                name={`from-${key}`}
                type="date"
                label={write("dashboard.needed_from_named", { paper: namePaper(key) })}
                value={days[key]}
                onChange={(day) => setDays((others) => ({ ...others, [key]: day }))}
              />
            )}
          </Inset>
        ))}
        <ReasonField />
      </Form>
    </Dialog>
  );
}
