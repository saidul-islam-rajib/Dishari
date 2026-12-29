import { useState } from "react";
import { useIsAllowed } from "@/shared/permissions.ts";
import { call } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Dialog, Loaded, Page } from "@/shared/ui/basics.tsx";
import { Field, Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { useChange } from "@/shared/useChange.ts";
import { SettingHistory } from "./SettingHistory.tsx";
import { type Setting, type SettingRules, settingsKey, useSettings, useSettingTexts } from "./settings.ts";

type Work = { kind: "change" | "history"; key: string };

export function SettingsPage() {
  const { write, language } = useTexts();
  const { describeSetting } = useSettingTexts();
  const settings = useSettings();
  const [search, setSearch] = useState("");
  const [work, setWork] = useState<Work>();
  const close = () => setWork(undefined);
  const wanted = search.trim().toLocaleLowerCase(language);
  const isWanted = (setting: Setting) =>
    [setting.key, ...Object.values(describeSetting(setting))].some((text) =>
      text.toLocaleLowerCase(language).includes(wanted),
    );

  return (
    <Page title={write("dashboard.settings")}>
      <div className="field">
        <label htmlFor="search">{write("dashboard.search")}</label>
        <input id="search" type="search" value={search} onChange={(event) => setSearch(event.target.value)} />
      </div>
      <Loaded query={settings}>
        {(all) => {
          const found = all.filter(isWanted);
          const chosen = all.find((setting) => setting.key === work?.key);

          return (
            <>
              <p role="status" className="help">
                {write("dashboard.settings_found", { found: found.length, all: all.length })}
              </p>
              {[...new Set(found.map((setting) => setting.service))].map((service) => (
                <section key={service} aria-label={service} className="group">
                  <h2>{service}</h2>
                  {found
                    .filter((setting) => setting.service === service)
                    .map((setting) => (
                      <SettingCard key={setting.key} setting={setting} onWork={setWork} />
                    ))}
                </section>
              ))}
              {chosen && work?.kind === "change" && <ChangeSetting setting={chosen} onClose={close} />}
              {chosen && work?.kind === "history" && <SettingHistory setting={chosen} onClose={close} />}
            </>
          );
        }}
      </Loaded>
    </Page>
  );
}

function SettingCard({ setting, onWork }: { setting: Setting; onWork: (work: Work) => void }) {
  const { write } = useTexts();
  const { describeSetting, showValue } = useSettingTexts();
  const canChange = useIsAllowed("settings.change");
  const { name, help } = describeSetting(setting);

  return (
    <article className="card setting" aria-label={name}>
      <div>
        <h3>{name}</h3>
        <p className="help">{help}</p>
        <code>{setting.key}</code>
      </div>
      <p>
        <strong>{showValue(setting.rules, setting.value)}</strong>
        {setting.value !== setting.defaultValue && (
          <span className="help">
            {" "}
            {write("dashboard.usual_value", { usual: showValue(setting.rules, setting.defaultValue) })}
          </span>
        )}
      </p>
      <div className="actions">
        {canChange && (
          <Button
            look="plain"
            aria-label={write("dashboard.change_named", { target: name })}
            onClick={() => onWork({ kind: "change", key: setting.key })}
          >
            {write("dashboard.change")}
          </Button>
        )}
        <Button
          look="plain"
          aria-label={write("dashboard.history_named", { target: name })}
          onClick={() => onWork({ kind: "history", key: setting.key })}
        >
          {write("dashboard.history")}
        </Button>
      </div>
    </article>
  );
}

function ChangeSetting({ setting, onClose }: { setting: Setting; onClose: () => void }) {
  const { write } = useTexts();
  const { describeSetting } = useSettingTexts();
  const change = useChange(settingsKey);
  const [{ version, value }] = useState(setting);
  const { name, help } = describeSetting(setting);

  async function save(given: FormValues) {
    await change(() =>
      call("PUT", "/admin/settings", {
        key: setting.key,
        value: given.value,
        version,
        reason: given.reason,
      }),
    );
    onClose();
  }

  return (
    <Dialog title={write("dashboard.change_named", { target: name })} onClose={onClose}>
      <p>{help}</p>
      <Form action="dashboard.save" send={save} onCancel={onClose}>
        <ValueField rules={setting.rules} value={value} />
        <ReasonField />
      </Form>
    </Dialog>
  );
}

function ValueField({ rules, value }: { rules: SettingRules; value: string }) {
  const { write } = useTexts();
  const { showValue } = useSettingTexts();
  const shared = { name: "value", label: write("dashboard.value"), value };

  switch (rules.kind) {
    case "Switch":
    case "Choice":
      return (
        <Field
          {...shared}
          choices={(rules.choices ?? ["true", "false"]).map((choice) => ({
            value: choice,
            label: showValue(rules, choice),
          }))}
        />
      );
    case "WholeNumber":
    case "Number":
      return (
        <Field
          {...shared}
          type="number"
          help={write("dashboard.between", { minimum: rules.minimum, maximum: rules.maximum })}
        />
      );
    default:
      return (
        <Field {...shared} help={write("dashboard.at_most_letters", { maximum: rules.maximumLength })} />
      );
  }
}
