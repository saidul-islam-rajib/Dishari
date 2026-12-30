import { useTexts } from "@/shared/texts.ts";
import { TextButton } from "@/shared/ui/layout.tsx";

const shownLetters = 8;

export const shorten = (id: string) => id.slice(-shownLetters);

export function PersonCode({ id, onPick }: { id: string; onPick?: (id: string) => void }) {
  const { write } = useTexts();
  const code = <code title={id}>{shorten(id)}</code>;

  return onPick ? (
    <TextButton
      label={write("dashboard.money_only_person", { code: shorten(id) })}
      onClick={() => onPick(id)}
    >
      {code}
    </TextButton>
  ) : (
    code
  );
}
