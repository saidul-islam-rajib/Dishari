import { useState } from "react";
import { SettingCard, SettingDialog, type SettingWork } from "@/features/settings/SettingCard.tsx";
import { type Setting, useSettings } from "@/features/settings/settings.ts";
import { useIsAllowed } from "@/shared/permissions.ts";
import { findText, type TextKey, useTexts, type Write } from "@/shared/texts.ts";
import { Button, Page } from "@/shared/ui/basics.tsx";
import { Badge, Card, Group, Help, OnOff, RowCard, Steps } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { contactKey, findFirst, moveWay, orderKey, readWays, ruleKeys, type Way } from "./signUp.ts";

function nameWay({ name, textKey }: Way, write: Write) {
  const known = findText(textKey);
  return known ? write(known) : name;
}

export function SignUpPage() {
  const { write } = useTexts();
  const settings = useSettings();
  const [work, setWork] = useState<SettingWork>();

  return (
    <Page title={write("dashboard.sign_up")} help={write("dashboard.sign_up_help")}>
      <Loaded query={settings}>
        {(all) => (
          <>
            <Preview settings={all} />
            <Ways settings={all} onWork={setWork} />
            <Cards title="dashboard.sign_up_with" keys={[contactKey]} settings={all} onWork={setWork} />
            <Cards title="dashboard.code_rules" keys={ruleKeys} settings={all} onWork={setWork} />
            <SettingDialog settings={all} work={work} onClose={() => setWork(undefined)} />
          </>
        )}
      </Loaded>
    </Page>
  );
}

function Preview({ settings }: { settings: Setting[] }) {
  const { write } = useTexts();
  const { asksEmail, ways } = findFirst(settings);
  const names = ways.map((way) => nameWay(way, write));

  return (
    <Card title={write("dashboard.people_see")}>
      <p>
        {write(asksEmail ? "dashboard.people_type_email" : "dashboard.people_type_number", {
          first: names[0] ?? "",
        })}
      </p>
      {names.length > 1 && (
        <Help>{write("dashboard.people_choose", { ways: names.slice(1).join(", ") })}</Help>
      )}
    </Card>
  );
}

function Ways({ settings, onWork }: { settings: Setting[]; onWork: (work: SettingWork) => void }) {
  const { write } = useTexts();
  const ways = readWays(settings);
  const first = ways.find(({ isOn }) => isOn);

  return (
    <Group title={write("dashboard.code_ways")} help={write("dashboard.code_ways_help")}>
      <Steps>
        {ways.map((way) => (
          <li key={way.name}>
            <WayCard way={way} ways={ways} isFirst={way === first} onWork={onWork} />
          </li>
        ))}
      </Steps>
      <Button look="plain" onClick={() => onWork({ kind: "history", key: orderKey })}>
        {write("dashboard.order_history")}
      </Button>
    </Group>
  );
}

function WayCard({
  way,
  ways,
  isFirst,
  onWork,
}: {
  way: Way;
  ways: Way[];
  isFirst: boolean;
  onWork: (work: SettingWork) => void;
}) {
  const { write } = useTexts();
  const canChange = useIsAllowed("settings.change");
  const target = nameWay(way, write);
  const place = ways.indexOf(way);
  const flip = write(way.isOn ? "dashboard.switch_off_named" : "dashboard.switch_on_named", { target });
  const moves = [
    { by: -1, look: "dashboard.move_up", named: "dashboard.move_up_named", isPossible: place > 0 },
    {
      by: 1,
      look: "dashboard.move_down",
      named: "dashboard.move_down_named",
      isPossible: place < ways.length - 1,
    },
  ] as const;

  return (
    <RowCard
      title={target}
      state={
        <>
          <OnOff isOn={way.isOn} />
          {isFirst && <Badge tone="info">{write("dashboard.used_first")}</Badge>}
        </>
      }
      actions={
        <>
          {canChange && (
            <>
              <Button
                look="plain"
                aria-label={flip}
                onClick={() =>
                  onWork({
                    kind: "change",
                    key: way.settingKey,
                    proposal: { title: flip, value: String(!way.isOn) },
                  })
                }
              >
                {write(way.isOn ? "dashboard.switch_off" : "dashboard.switch_on")}
              </Button>
              {moves
                .filter(({ isPossible }) => isPossible)
                .map(({ by, look, named }) => {
                  const title = write(named, { target });
                  return (
                    <Button
                      key={by}
                      look="plain"
                      aria-label={title}
                      onClick={() =>
                        onWork({
                          kind: "change",
                          key: orderKey,
                          proposal: { title, value: moveWay(ways, way.name, by) },
                        })
                      }
                    >
                      {write(look)}
                    </Button>
                  );
                })}
            </>
          )}
          <Button
            look="plain"
            aria-label={write("dashboard.history_named", { target })}
            onClick={() => onWork({ kind: "history", key: way.settingKey })}
          >
            {write("dashboard.history")}
          </Button>
        </>
      }
    />
  );
}

function Cards({
  title,
  keys,
  settings,
  onWork,
}: {
  title: TextKey;
  keys: string[];
  settings: Setting[];
  onWork: (work: SettingWork) => void;
}) {
  const { write } = useTexts();
  const found = keys.flatMap((key) => settings.filter((setting) => setting.key === key));

  return (
    <Group title={write(title)}>
      {found.map((setting) => (
        <SettingCard key={setting.key} setting={setting} onWork={onWork} />
      ))}
    </Group>
  );
}
