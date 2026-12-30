import type { ReactNode } from "react";

export function Paper({ title, children }: { title: string; children: ReactNode }) {
  return (
    <article className="paper" aria-label={title}>
      <h2>{title}</h2>
      {children}
    </article>
  );
}

export function PaperPart({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="paper-part">
      <h3>{title}</h3>
      {children}
    </section>
  );
}
