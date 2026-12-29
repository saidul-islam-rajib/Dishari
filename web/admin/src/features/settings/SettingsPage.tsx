import { useState } from "react";
import { useTexts } from "@/shared/texts.ts";
import { Loaded, Page } from "@/shared/ui/basics.tsx";
import { SettingCard, SettingDialog, type SettingWork } from "./SettingCard.tsx";
import { type Setting, useSettings, useSettingTexts } from "./settings.ts";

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
    <Page title={write("dashboard.settings")}>
      <div className="field">
        <label htmlFor="search">{write("dashboard.search")}</label>
        <input id="search" type="search" value={search} onChange={(event) => setSearch(event.target.value)} />
      </div>
      <Loaded query={settings}>
        {(all) => {
          const found = all.filter(isWanted);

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
              <SettingDialog settings={all} work={work} onClose={() => setWork(undefined)} />
            </>
          );
        }}
      </Loaded>
    </Page>
  );
}
