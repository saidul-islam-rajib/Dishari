import { useState } from "react";
import { findText, useTexts, type Write } from "@/shared/texts.ts";
import { Page } from "@/shared/ui/basics.tsx";
import { Search } from "@/shared/ui/form.tsx";
import { Group, Help } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";
import { SettingCard, SettingDialog, type SettingWork } from "./SettingCard.tsx";
import { type Setting, useSettings, useSettingTexts } from "./settings.ts";

function nameService(service: string, write: Write) {
  const known = findText(`dashboard.service.${service}`);
  return known ? write(known) : service;
}

export function SettingsPage() {
  const { write, language } = useTexts();
  const { describeSetting } = useSettingTexts();
  const settings = useSettings();
  const [search, setSearch] = useState("");
  const [work, setWork] = useState<SettingWork>();
  const wanted = search.trim().toLocaleLowerCase(language);
  const isWanted = (setting: Setting) =>
    [setting.key, ...Object.values(describeSetting(setting))].some((text) =>
      text.toLocaleLowerCase(language).includes(wanted),
    );

  return (
    <Page title={write("dashboard.settings")} help={write("dashboard.settings_help")}>
      <Search label={write("dashboard.search")} value={search} onChange={setSearch} />
      <Loaded query={settings}>
        {(all) => {
          const found = all.filter(isWanted);

          return (
            <>
              <Help role="status">
                {write("dashboard.settings_found", { found: found.length, all: all.length })}
              </Help>
              {[...new Set(found.map((setting) => setting.service))].map((service) => (
                <Group key={service} title={nameService(service, write)}>
                  {found
                    .filter((setting) => setting.service === service)
                    .map((setting) => (
                      <SettingCard key={setting.key} setting={setting} onWork={setWork} />
                    ))}
                </Group>
              ))}
              <SettingDialog settings={all} work={work} onClose={() => setWork(undefined)} />
            </>
          );
        }}
      </Loaded>
    </Page>
  );
}
