import { type ReactNode, useEffect, useRef } from "react";
import { Help } from "@/shared/ui/layout.tsx";

export function Panel({ title, help, children }: { title: string; help?: string; children: ReactNode }) {
  const heading = useRef<HTMLHeadingElement>(null);

  useEffect(() => heading.current?.focus(), []);

  return (
    <section className="card" aria-label={title}>
      <h2 ref={heading} tabIndex={-1}>
        {title}
      </h2>
      {help && <Help>{help}</Help>}
      {children}
    </section>
  );
}
