import { useNavigate } from "react-router";
import { call } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Page } from "@/shared/ui/basics.tsx";
import { Field, Form, type FormValues } from "@/shared/ui/form.tsx";
import { Alone } from "@/shared/ui/layout.tsx";

export function FirstOwnerPage() {
  const { write } = useTexts();
  const navigate = useNavigate();

  async function setUp({ setupCode, name, number }: FormValues) {
    const invitation = await call<{ token: string }>("POST", "/staff/first-owner", {
      setupCode,
      name,
      number,
    });
    await navigate(`/join#${invitation.token}`);
  }

  return (
    <Alone>
      <Page title={write("dashboard.first_owner")}>
        <p>{write("dashboard.first_owner_help")}</p>
        <Form action="dashboard.continue" send={setUp}>
          <Field name="setupCode" label={write("dashboard.setup_code")} type="password" />
          <Field name="name" label={write("dashboard.name")} autoComplete="name" />
          <Field name="number" label={write("dashboard.number")} type="tel" autoComplete="tel" />
        </Form>
      </Page>
    </Alone>
  );
}
