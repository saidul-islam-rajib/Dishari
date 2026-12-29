import { type ReactNode, useEffect, useRef } from "react";

export function Panel({ title, help, children }: { title: string; help?: string; children: ReactNode }) {
  const heading = useRef<HTMLHeadingElement>(null);

  useEffect(() => heading.current?.focus(), []);

  return (
    <section className="card" aria-label={title}>
      <h2 ref={heading} tabIndex={-1}>
        {title}
      </h2>
      {help && <p className="help">{help}</p>}
      {children}
    </section>
  );
}
