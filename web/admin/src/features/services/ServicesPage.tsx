import { useState } from "react";
import { useIsAllowed } from "@/shared/permissions.ts";
import { callIdentity } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Dialog, Page, showDay } from "@/shared/ui/basics.tsx";
import { Check, Field, Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { Icon } from "@/shared/ui/Icon.tsx";
import { serviceIcon } from "@/shared/ui/icons.ts";
import { Badge, Fields, RowCard } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { useChange } from "@/shared/useChange.ts";
import { type CompanyService, servicesKey, servicesPath, useServices } from "./services.ts";

export function ServicesPage() {
  const { write } = useTexts();
  const services = useServices();

  return (
    <Page title={write("dashboard.services")} help={write("dashboard.services_help")}>
      <Loaded query={services}>
        {(list) => list.map((service) => <ServiceCard key={service.service} service={service} />)}
      </Loaded>
    </Page>
  );
}

function ServiceCard({ service }: { service: CompanyService }) {
  const { write, language } = useTexts();
  const canChange = useIsAllowed("services.change");
  const [isOpen, setIsOpen] = useState(false);
  const words = service.texts[language] ?? service.texts.en;
  const name = words?.name ?? service.service;
  const { licence } = service;

  return (
    <>
      <RowCard
        title={name}
        sign={<Icon name={serviceIcon(service.service)} />}
        about={
          <>
            <p>{words?.help}</p>
            {licence && (
              <p>
                {write("dashboard.licence_line", {
                  number: licence.number,
                  by: licence.givenBy,
                  from: showDay(licence.firstDay, write),
                  to: showDay(licence.lastDay, write),
                })}
              </p>
            )}
          </>
        }
        state={
          <>
            <ServiceState service={service} />
            {!licence && <Badge tone="warn">{write("dashboard.no_licence")}</Badge>}
          </>
        }
        actions={
          canChange && (
            <Button
              look="plain"
              aria-label={write("dashboard.change_named", { target: name })}
              onClick={() => setIsOpen(true)}
            >
              {write("dashboard.change")}
            </Button>
          )
        }
      />
      {isOpen && <EditService service={service} name={name} onDone={() => setIsOpen(false)} />}
    </>
  );
}

function ServiceState({ service: { isOn, isOpen } }: { service: CompanyService }) {
  const { write } = useTexts();

  if (isOpen) {
    return <Badge tone="good">{write("dashboard.service_open")}</Badge>;
  }

  return isOn ? (
    <Badge tone="bad" icon="triangle-alert">
      {write("dashboard.service_without_licence")}
    </Badge>
  ) : (
    <Badge>{write("dashboard.off")}</Badge>
  );
}

interface EditServiceProps {
  service: CompanyService;
  name: string;
  onDone: () => void;
}

function EditService({ service, name, onDone }: EditServiceProps) {
  const { write } = useTexts();
  const change = useChange(servicesKey);
  const { licence } = service;

  async function save({ isOn, reason, number = "", givenBy = "", firstDay, lastDay }: FormValues) {
    const hasLicence = [number.trim(), givenBy.trim(), firstDay, lastDay].some(Boolean);
    await change(() =>
      callIdentity("POST", servicesPath, {
        service: service.service,
        licence: hasLicence
          ? { number, givenBy, firstDay: firstDay || undefined, lastDay: lastDay || undefined }
          : null,
        isOn: Boolean(isOn),
        version: service.version,
        reason,
      }),
    );
    onDone();
  }

  return (
    <Dialog title={write("dashboard.change_named", { target: name })} onClose={onDone}>
      <Form action="dashboard.save" send={save} onCancel={onDone}>
        <Check
          name="isOn"
          label={write("dashboard.service_on")}
          help={write("dashboard.service_on_help")}
          isChecked={service.isOn}
        />
        <Field name="number" label={write("dashboard.licence_number")} value={licence?.number} />
        <Field
          name="givenBy"
          label={write("dashboard.licence_by")}
          help={write("dashboard.licence_by_help")}
          value={licence?.givenBy}
        />
        <Fields>
          <Field
            name="firstDay"
            type="date"
            label={write("dashboard.licence_first_day")}
            value={licence?.firstDay}
          />
          <Field
            name="lastDay"
            type="date"
            label={write("dashboard.licence_last_day")}
            value={licence?.lastDay}
          />
        </Fields>
        <ReasonField />
      </Form>
    </Dialog>
  );
}
