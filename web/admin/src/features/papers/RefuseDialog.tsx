import { type TextKey, useTexts } from "@/shared/texts.ts";
import { Dialog } from "@/shared/ui/basics.tsx";
import { Field, Form, type FormValues } from "@/shared/ui/form.tsx";
import { Help } from "@/shared/ui/layout.tsx";
import { type Refusal, usePaperNames } from "./papers.ts";

interface RefuseDialogProps {
  title: string;
  help: TextKey;
  refusals: Refusal[];
  send: (answer: { refusal: string; note: string | null }) => Promise<void>;
  onDone: () => void;
}

export function RefuseDialog({ title, help, refusals, send, onDone }: RefuseDialogProps) {
  const { write } = useTexts();
  const { nameRefusal } = usePaperNames({ refusals });

  async function refuse({ refusal, note }: FormValues) {
    await send({ refusal: refusal ?? "", note: note || null });
    onDone();
  }

  return (
    <Dialog title={title} onClose={onDone}>
      <Form action="dashboard.paper_refuse" send={refuse} isDangerous onCancel={onDone}>
        <Help>{write(help)}</Help>
        <Field
          name="refusal"
          label={write("dashboard.paper_refusal")}
          value={refusals[0]?.key}
          choices={refusals.map(({ key }) => ({ value: key, label: nameRefusal(key) }))}
        />
        <Field
          name="note"
          label={write("dashboard.paper_note")}
          help={write("dashboard.paper_note_help")}
          isLong
        />
      </Form>
    </Dialog>
  );
}
