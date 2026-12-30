import { type ButtonHTMLAttributes, type ReactNode, useEffect, useId, useRef, useState } from "react";
import { explain, findProblems } from "../api.ts";
import { type TextKey, useTexts, type Write } from "../texts.ts";
import { Icon } from "./Icon.tsx";
import type { IconName } from "./icons.ts";
import { Empty } from "./layout.tsx";

type ButtonProps = ButtonHTMLAttributes<HTMLButtonElement> & {
  look?: "main" | "plain" | "danger" | "menu";
  icon?: IconName;
  isBusy?: boolean;
};

export function Button({
  look = "main",
  icon,
  isBusy = false,
  type = "button",
  children,
  ...rest
}: ButtonProps) {
  return (
    <button {...rest} type={type} className={`button ${look}`} aria-busy={isBusy} aria-disabled={isBusy}>
      {icon && <Icon name={icon} size="small" />}
      {children}
    </button>
  );
}

export function Notice({ tone, children }: { tone: "good" | "warn" | "bad"; children: ReactNode }) {
  return (
    <div className={`notice ${tone}`} role={tone === "good" ? "status" : "alert"} tabIndex={-1}>
      {children}
    </div>
  );
}

export function Page({
  title,
  help,
  actions,
  children,
}: {
  title: string;
  help?: string;
  actions?: ReactNode;
  children: ReactNode;
}) {
  const heading = useRef<HTMLHeadingElement>(null);
  const { write } = useTexts();

  const tab = `${title} · ${write("dashboard.title")}`;

  useEffect(() => {
    document.title = tab;
    heading.current?.focus();
  }, [tab]);

  return (
    <>
      <header className="page-head">
        <h1 ref={heading} tabIndex={-1}>
          {title}
        </h1>
        {actions && <div className="actions">{actions}</div>}
      </header>
      {help && <p className="help">{help}</p>}
      {children}
    </>
  );
}

export function Problems({ error }: { error: unknown }) {
  const { write } = useTexts();

  return (
    Boolean(error) && (
      <Notice tone="bad">
        {findProblems(error).map((problem) => (
          <p key={problem.code}>{explain(problem, write)}</p>
        ))}
      </Notice>
    )
  );
}

interface LoadedProps<T> {
  query: { data: T | undefined; error: unknown; refetch: () => unknown };
  children: (data: T) => ReactNode;
}

export function Loaded<T>({ query, children }: LoadedProps<T>) {
  const { write } = useTexts();

  if (query.data !== undefined) {
    return children(query.data);
  }

  if (query.error) {
    return (
      <>
        <Problems error={query.error} />
        <Button look="plain" onClick={() => query.refetch()}>
          {write("dashboard.try_again")}
        </Button>
      </>
    );
  }

  return (
    <p role="status" className="loading">
      {write("dashboard.loading")}
    </p>
  );
}

interface DialogProps {
  title: string;
  onClose: () => void;
  isWide?: boolean;
  children: ReactNode;
}

export function Dialog({ title, onClose, isWide = false, children }: DialogProps) {
  const dialog = useRef<HTMLDialogElement>(null);
  const id = useId();

  useEffect(() => {
    const shown = dialog.current;
    const opener = document.activeElement;
    shown?.showModal();

    return () => {
      shown?.close();

      if (opener instanceof HTMLElement) {
        opener.focus();
      }
    };
  }, []);

  return (
    <dialog
      ref={dialog}
      className={isWide ? "wide" : undefined}
      aria-labelledby={id}
      onCancel={(event) => {
        event.preventDefault();
        onClose();
      }}
    >
      <h2 id={id} className="dialog-title">
        {title}
      </h2>
      {children}
    </dialog>
  );
}

export interface Column<T> {
  title: TextKey;
  show: (row: T) => ReactNode;
}

interface TableProps<T> {
  label?: string;
  rows: T[];
  columns: Column<T>[];
  keyOf: (row: T) => string;
  empty: TextKey;
}

export function Table<T>({ label, rows, columns, keyOf, empty }: TableProps<T>) {
  const { write } = useTexts();

  if (rows.length === 0) {
    return <Empty>{write(empty)}</Empty>;
  }

  return (
    <section className="table" aria-label={label}>
      <table>
        <thead>
          <tr>
            {columns.map((column) => (
              <th key={column.title} scope="col">
                {write(column.title)}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => (
            <tr key={keyOf(row)}>
              {columns.map((column) => (
                <td key={column.title} data-label={write(column.title)}>
                  {column.show(row)}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </section>
  );
}

const noon = 12;
const twoDigits = (value: number) => String(value).padStart(2, "0");

export function showMoment(at: string, write: Write, isExact = false) {
  const time = new Date(at);
  const hour = time.getHours();
  const parts = [hour % noon || noon, twoDigits(time.getMinutes())];
  const clock = [...parts, ...(isExact ? [twoDigits(time.getSeconds())] : [])].join(":");

  return write(time.getFullYear() === new Date().getFullYear() ? "app.moment" : "app.moment_year", {
    day: time.getDate(),
    month: write(`month.${time.getMonth() + 1}` as TextKey),
    year: time.getFullYear(),
    clock: write(hour < noon ? "clock.am" : "clock.pm", { clock }),
  });
}

export function showDay(date: string, write: Write) {
  const [year, month, day] = date.split("-").map(Number);
  return write("dashboard.whole_day", { day, month: write(`month.${month}` as TextKey), year });
}

export function Moment({ at, isExact = false }: { at: string; isExact?: boolean }) {
  const { write } = useTexts();
  return <time dateTime={at}>{showMoment(at, write, isExact)}</time>;
}

const second = 1000;
const minute = 60;

export function Since({ at, text }: { at: string; text: TextKey }) {
  const { write } = useTexts();
  const [now, setNow] = useState(Date.now);

  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), second);
    return () => clearInterval(timer);
  }, []);

  const seconds = Math.max(0, Math.floor((now - Date.parse(at)) / second));
  const minutes = Math.floor(seconds / minute);
  const shown = [
    ...(minutes >= minute ? [Math.floor(minutes / minute), twoDigits(minutes % minute)] : [minutes]),
    twoDigits(seconds % minute),
  ];

  return <span role="timer">{write(text, { time: shown.join(":") })}</span>;
}

export function CopyButton({ text, label, done }: { text: string; label: TextKey; done: TextKey }) {
  const { write } = useTexts();
  const [isCopied, setIsCopied] = useState(false);

  return (
    <Button look="plain" onClick={() => navigator.clipboard.writeText(text).then(() => setIsCopied(true))}>
      {write(isCopied ? done : label)}
    </Button>
  );
}
