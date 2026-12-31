import { useQuery } from "@tanstack/react-query";
import { QRCodeSVG } from "qrcode.react";
import { useState } from "react";
import { useLocation } from "react-router";
import { call } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Notice, Page } from "@/shared/ui/basics.tsx";
import { Field, Form } from "@/shared/ui/form.tsx";
import { Alone, ButtonLink, Codes } from "@/shared/ui/layout.tsx";
import { Loaded } from "@/shared/ui/states.tsx";

interface SecondStep {
  name: string;
  secret: string;
  address: string;
}

const qrSize = 192;

export function JoinPage() {
  const { write } = useTexts();
  const token = useLocation().hash.slice(1);
  const [spareCodes, setSpareCodes] = useState<string[]>();
  const setup = useQuery({
    queryKey: ["invitation", token],
    queryFn: () => call<SecondStep>("POST", "/staff/invitation", { token }),
    enabled: !spareCodes,
    gcTime: 0,
  });

  async function join({ password = "", code = "" }) {
    setSpareCodes((await call<{ codes: string[] }>("POST", "/staff/join", { token, password, code })).codes);
  }

  return (
    <Alone>
      {spareCodes ? (
        <Page title={write("dashboard.spare_codes")}>
          <Notice tone="good">{write("dashboard.joined")}</Notice>
          <p>{write("dashboard.spare_codes_help")}</p>
          <Codes>
            {spareCodes.map((code) => (
              <li key={code}>
                <code>{code}</code>
              </li>
            ))}
          </Codes>
          <ButtonLink to="/">{write("dashboard.sign_in")}</ButtonLink>
        </Page>
      ) : (
        <Page title={write("dashboard.join")}>
          <Loaded query={setup}>
            {(step) => (
              <>
                <p>{write("dashboard.join_help", { person: step.name })}</p>
                <figure>
                  <QRCodeSVG
                    value={step.address}
                    size={qrSize}
                    marginSize={2}
                    title={write("dashboard.qr_code")}
                  />
                  <figcaption>
                    {write("dashboard.secret_help")} <code>{step.secret}</code>
                  </figcaption>
                </figure>
                <Form action="dashboard.join" send={join}>
                  <Field
                    name="password"
                    label={write("dashboard.new_password")}
                    help={write("dashboard.new_password_help")}
                    type="password"
                    autoComplete="new-password"
                  />
                  <Field
                    name="code"
                    label={write("dashboard.app_code")}
                    help={write("dashboard.app_code_help")}
                    autoComplete="one-time-code"
                  />
                </Form>
              </>
            )}
          </Loaded>
        </Page>
      )}
    </Alone>
  );
}
