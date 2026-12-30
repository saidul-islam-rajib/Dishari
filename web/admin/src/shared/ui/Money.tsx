import type { ReactNode } from "react";
import { useMoney } from "@/shared/money.ts";
import { type TextKey, useTexts } from "@/shared/texts.ts";
import { Aside } from "./layout.tsx";

export function Amount({ paisa, under }: { paisa: number; under?: ReactNode }) {
  const show = useMoney();

  return (
    <>
      <strong className="amount">{show(paisa)}</strong>
      {under && (
        <>
          <br />
          <Aside>{under}</Aside>
        </>
      )}
    </>
  );
}

export interface ShownSum {
  title: TextKey;
  help: TextKey;
  paisa: number;
}

export function Sums({ sums }: { sums: ShownSum[] }) {
  const { write } = useTexts();
  const show = useMoney();

  return (
    <dl className="sums">
      {sums.map(({ title, help, paisa }) => (
        <div key={title}>
          <dt>{write(title)}</dt>
          <dd>{show(paisa)}</dd>
          <dd className="help">{write(help)}</dd>
        </div>
      ))}
    </dl>
  );
}
