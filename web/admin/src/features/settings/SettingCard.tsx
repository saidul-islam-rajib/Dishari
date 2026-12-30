import { useState } from "react";
import { useIsAllowed } from "@/shared/permissions.ts";
import { call } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Button, Dialog } from "@/shared/ui/basics.tsx";
import { Field, Form, type FormValues, ReasonField } from "@/shared/ui/form.tsx";
import { Aside, Help, RowCard } from "@/shared/ui/layout.tsx";
import { useChange } from "@/shared/useChange.ts";
import { SettingHistory } from "./SettingHistory.tsx";
import { type Setting, type SettingRules, settingsKey, useSettingTexts } from "./settings.ts";

interface Proposal {
  title: string;
  value: string;
}

export type SettingWork =
  { kind: "change"; key: string; proposal?: Proposal } | { kind: "history"; key: string };

export function SettingCard({ setting, onWork }: { setting: Setting; onWork: (work: SettingWork) => void }) {
  const { write } = useTexts();
  const { describeSetting, showValue } = useSettingTexts();
  const canChange = useIsAllowed("settings.change");
  const { name, help } = describeSetting(setting);

  return (
    <RowCard
      title={name}
      about={
        <>
          <Help>{help}</Help>
          <code>{setting.key}</code>
        </>
      }
      state={
        <p>
          <strong>{showValue(setting.rules, setting.value)}</strong>
          {setting.value !== setting.defaultValue && (
            <Aside>
              {" "}
              {write("dashboard.usual_value", { usual: showValue(setting.rules, setting.defaultValue) })}
            </Aside>
          )}
        </p>
      }
      actions={
        <>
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
        </>
      }
    />
  );
}

export function SettingDialog({
  settings,
  work,
  onClose,
}: {
  settings: Setting[];
  work: SettingWork | undefined;
  onClose: () => void;
}) {
  const setting = settings.find(({ key }) => key === work?.key);

  if (!setting || !work) {
    return null;
  }

  return work.kind === "history" ? (
    <SettingHistory setting={setting} onClose={onClose} />
  ) : (
    <ChangeSetting setting={setting} proposal={work.proposal} onClose={onClose} />
  );
}

function ChangeSetting({
  setting,
  proposal,
  onClose,
}: {
  setting: Setting;
  proposal: Proposal | undefined;
  onClose: () => void;
}) {
  const { write } = useTexts();
  const { describeSetting } = useSettingTexts();
  const change = useChange(settingsKey);
  const [{ version, value }] = useState(setting);
  const { name, help } = describeSetting(setting);

  async function save(given: FormValues) {
    await change(() =>
      call("PUT", "/admin/settings", {
        key: setting.key,
        value: proposal?.value ?? given.value,
        version,
        reason: given.reason,
      }),
    );
    onClose();
  }

  return (
    <Dialog title={proposal?.title ?? write("dashboard.change_named", { target: name })} onClose={onClose}>
      <p>{help}</p>
      <Form action="dashboard.save" send={save} onCancel={onClose}>
        {!proposal && <ValueField rules={setting.rules} value={value} />}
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
