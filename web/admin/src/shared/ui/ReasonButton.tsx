import { type ReactNode, useState } from "react";
import { type TextKey, useTexts } from "../texts.ts";
import { Button, Dialog } from "./basics.tsx";
import { Form, type FormValues, ReasonField } from "./form.tsx";

interface ReasonButtonProps {
  text: TextKey;
  title: string;
  send: (reason: string, values: FormValues, data: FormData) => Promise<unknown>;
  help?: TextKey;
  isDangerous?: boolean;
  children?: ReactNode;
}

export function ReasonButton({ text, title, send, help, isDangerous = false, children }: ReasonButtonProps) {
  const { write } = useTexts();
  const [isOpen, setIsOpen] = useState(false);
  const close = () => setIsOpen(false);

  async function finish(values: FormValues, data: FormData) {
    await send(values.reason ?? "", values, data);
    close();
  }

  return (
    <>
      <Button look="plain" aria-label={title} onClick={() => setIsOpen(true)}>
        {write(text)}
      </Button>
      {isOpen && (
        <Dialog title={title} onClose={close}>
          <Form action={text} send={finish} isDangerous={isDangerous} onCancel={close}>
            {help && <p>{write(help)}</p>}
            {children}
            <ReasonField />
          </Form>
        </Dialog>
      )}
    </>
  );
}
