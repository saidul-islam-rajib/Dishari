import { useState } from "react";
import { useTexts } from "@/shared/texts.ts";
import { Page } from "@/shared/ui/basics.tsx";
import { Chooser, Field, Form } from "@/shared/ui/form.tsx";
import { Badge, Card, Empty, PickRow, PlainList, Split } from "@/shared/ui/layout.tsx";
import { Paged } from "@/shared/ui/paged.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { PersonCheck } from "./PersonCheck.tsx";
import {
  type RiderAccount,
  type RiderState,
  stateTones,
  usePaperNames,
  usePaperWords,
  useRiderAccounts,
} from "./papers.ts";

const states = ["Approved", "Stopped", "Waiting", "Refused", "Open"] as const satisfies RiderState[];

export function RiderAccountsPage() {
  const { write } = useTexts();
  const words = usePaperWords();
  const [openId, setOpenId] = useState<string>();

  return (
    <Page title={write("dashboard.rider_accounts")} help={write("dashboard.rider_accounts_help")}>
      <Split side={<Riders openId={openId} onOpen={setOpenId} />}>
        <Loaded query={words}>
          {(known) =>
            openId ? (
              <PersonCheck key={openId} accountId={openId} words={known} />
            ) : (
              <Empty>{write("dashboard.rider_accounts_choose")}</Empty>
            )
          }
        </Loaded>
      </Split>
    </Page>
  );
}

interface RidersProps {
  openId: string | undefined;
  onOpen: (accountId: string) => void;
}

function Riders({ openId, onOpen }: RidersProps) {
  const { write } = useTexts();
  const { nameVehicle } = usePaperNames(undefined);
  const [state, setState] = useState("");
  const [plate, setPlate] = useState("");
  const riders = useRiderAccounts({ ...(state && { state }), ...(plate && { plate }) });
  const describe = ({ vehicle, plate: shown, city }: RiderAccount) =>
    [vehicle && nameVehicle(vehicle), shown, city].filter(Boolean).join(", ");

  return (
    <Card title={write("dashboard.rider_accounts_find")}>
      <Form
        action="dashboard.rider_accounts_search"
        send={async (values) => setPlate((values.plate ?? "").trim())}
      >
        <Field name="plate" label={write("dashboard.plate")} help={write("dashboard.plate_help")} />
      </Form>
      <Chooser
        label={write("dashboard.rider_state")}
        value={state}
        choices={[
          { value: "", label: write("dashboard.rider_accounts_all") },
          ...states.map((value) => ({ value, label: write(`dashboard.rider_state.${value}`) })),
        ]}
        onChoose={setState}
      />
      <Paged query={riders}>
        {(rows) =>
          rows.length === 0 ? (
            <Empty>{write("dashboard.rider_accounts_none")}</Empty>
          ) : (
            <PlainList>
              {rows.map((row) => (
                <PickRow
                  key={row.accountId}
                  name={row.name}
                  about={describe(row)}
                  end={
                    <Badge tone={stateTones[row.state]}>{write(`dashboard.rider_state.${row.state}`)}</Badge>
                  }
                  isPicked={row.accountId === openId}
                  onPick={() => onOpen(row.accountId)}
                />
              ))}
            </PlainList>
          )
        }
      </Paged>
    </Card>
  );
}
