import { signIn, useSession } from "@/shared/session.ts";
import { useTexts } from "@/shared/texts.ts";
import { Notice, Page } from "@/shared/ui/basics.tsx";
import { Field, Form } from "@/shared/ui/form.tsx";
import { Alone } from "@/shared/ui/layout.tsx";

export function SignInPage() {
  const { write } = useTexts();
  const { hasExpired } = useSession();

  return (
    <Alone>
      <Page title={write("dashboard.sign_in")}>
        {hasExpired && <Notice tone="good">{write("dashboard.session_ended")}</Notice>}
        <Form
          action="dashboard.sign_in"
          send={({ number = "", password = "", code = "" }) => signIn({ number, password, code })}
        >
          <Field name="number" label={write("dashboard.number")} type="tel" autoComplete="username" />
          <Field
            name="password"
            label={write("dashboard.password")}
            type="password"
            autoComplete="current-password"
          />
          <Field
            name="code"
            label={write("dashboard.second_step")}
            help={write("dashboard.second_step_help")}
            autoComplete="one-time-code"
          />
        </Form>
      </Page>
    </Alone>
  );
}
